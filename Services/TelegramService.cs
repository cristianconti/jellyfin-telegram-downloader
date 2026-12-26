using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;
using TL;
using WTelegram;

namespace Jellyfin.Plugin.TelegramDownloader.Services;

public class TelegramService : IDisposable
{
    private readonly IApplicationPaths _appPaths;
    private readonly ILibraryManager _libraryManager;
    private readonly ILogger<TelegramService> _logger;
    private readonly System.Threading.Channels.Channel<DownloadJobDto> _downloadQueue = System.Threading.Channels.Channel.CreateUnbounded<DownloadJobDto>();
    private readonly ConcurrentDictionary<string, DownloadJobDto> _jobs = new();
    private readonly CancellationTokenSource _cts = new();

    private Client? _client;
    private TaskCompletionSource<string>? _authInputTcs;
    private TelegramAuthState _state = TelegramAuthState.Disconnected;
    private string? _lastError;
    private string? _loggedUser;
    private int _apiId;
    private string _apiHash = string.Empty;
    private string _phone = string.Empty;

    public TelegramService(
        IApplicationPaths appPaths,
        ILibraryManager libraryManager,
        ILogger<TelegramService> logger)
    {
        _appPaths = appPaths;
        _libraryManager = libraryManager;
        _logger = logger;

        // Start background download worker
        _ = Task.Run(ProcessDownloadQueueAsync, _cts.Token);

        // Auto-connect on startup if session and credentials exist
        var cfg = Plugin.Instance?.Configuration;
        var sessionPath = Path.Combine(_appPaths.PluginConfigurationsPath, "TelegramDownloader", "telegram.session");
        if (cfg != null && cfg.ApiId > 0 && !string.IsNullOrWhiteSpace(cfg.ApiHash) && !string.IsNullOrWhiteSpace(cfg.PhoneNumber) && File.Exists(sessionPath))
        {
            _ = StartLoginAsync(cfg.ApiId, cfg.ApiHash, cfg.PhoneNumber);
        }
    }

    public TelegramStatusDto GetStatus() => new()
    {
        State = _state.ToString(),
        UserName = _loggedUser,
        ErrorMessage = _lastError
    };

    public Task StartLoginAsync(int apiId, string apiHash, string phoneNumber)
    {
        _apiId = apiId;
        _apiHash = apiHash;
        _phone = phoneNumber;
        _lastError = null;

        _client?.Dispose();
        _client = new Client(ConfigCallback);
        _state = TelegramAuthState.Connecting;

        _ = Task.Run(async () =>
        {
            try
            {
                var user = await _client.LoginUserIfNeeded().ConfigureAwait(false);
                _loggedUser = string.IsNullOrWhiteSpace(user.username)
                    ? $"{user.first_name} {user.last_name}".Trim()
                    : $"@{user.username}";
                _state = TelegramAuthState.Connected;
                _logger.LogInformation("Telegram connected as {User}", _loggedUser);
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                _state = TelegramAuthState.Error;
                _logger.LogError(ex, "Telegram login failed");
            }
        });

        return Task.CompletedTask;
    }

    public void SubmitAuthInput(string value)
    {
        _authInputTcs?.TrySetResult(value);
    }

    private string? ConfigCallback(string what)
    {
        switch (what)
        {
            case "api_id":
                return _apiId.ToString();
            case "api_hash":
                return _apiHash;
            case "phone_number":
                return _phone;
            case "session_pathname":
                var dir = Path.Combine(_appPaths.PluginConfigurationsPath, "TelegramDownloader");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "telegram.session");
            case "verification_code":
                _state = TelegramAuthState.WaitingForCode;
                _authInputTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _authInputTcs.Task.GetAwaiter().GetResult();
            case "password":
                _state = TelegramAuthState.WaitingForPassword;
                _authInputTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _authInputTcs.Task.GetAwaiter().GetResult();
            default:
                return null;
        }
    }

    public async Task<List<ChatDto>> GetChatsAsync()
    {
        EnsureConnected();
        var chats = await _client!.Messages_GetAllChats().ConfigureAwait(false);
        return chats.chats.Values
            .Select(c => new ChatDto
            {
                Id = c.ID,
                Title = c.Title,
                Type = c is TL.Channel ch ? (ch.IsChannel ? "Channel" : "Supergroup") : "Group"
            })
            .OrderBy(c => c.Title)
            .ToList();
    }

    public async Task<List<SearchResultDto>> SearchAsync(string query, long? chatId = null, int limit = 40)
    {
        EnsureConnected();
        var results = new List<SearchResultDto>();
        var allChats = await _client!.Messages_GetAllChats().ConfigureAwait(false);

        if (chatId.HasValue && allChats.chats.TryGetValue(chatId.Value, out var targetChat))
        {
            var res = await _client.Messages_Search(
                peer: targetChat,
                q: query,
                filter: new InputMessagesFilterDocument(),
                limit: limit).ConfigureAwait(false);

            AppendMessages(res.Messages, allChats.chats, results);
        }
        else
        {
            var res = await _client.Messages_SearchGlobal(
                q: query,
                filter: new InputMessagesFilterDocument(),
                limit: limit).ConfigureAwait(false);

            AppendMessages(res.Messages, allChats.chats, results);
        }

        return results;
    }

    private static void AppendMessages(
        IEnumerable<MessageBase> messages,
        IDictionary<long, ChatBase> chats,
        List<SearchResultDto> results)
    {
        foreach (var msgBase in messages)
        {
            if (msgBase is not Message msg || msg.media is not MessageMediaDocument { document: Document doc })
            {
                continue;
            }

            var peerId = msg.peer_id.ID;
            var chatTitle = chats.TryGetValue(peerId, out var c) ? c.Title : peerId.ToString();
            var fileName = doc.Filename;
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = $"telegram_{peerId}_{msg.id}.bin";
            }

            results.Add(new SearchResultDto
            {
                ChatId = peerId,
                ChatTitle = chatTitle,
                MessageId = msg.id,
                FileName = fileName,
                FileSize = doc.size,
                Date = msg.Date,
                Caption = msg.message ?? string.Empty
            });
        }
    }

    public List<string> GetAllowedBaseFolders()
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vf in _libraryManager.GetVirtualFolders())
        {
            foreach (var loc in vf.Locations)
            {
                if (!string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                {
                    folders.Add(Path.GetFullPath(loc));
                }
            }
        }

        var defaultPath = Plugin.Instance?.Configuration.DefaultDownloadPath;
        if (!string.IsNullOrWhiteSpace(defaultPath) && Directory.Exists(defaultPath))
        {
            folders.Add(Path.GetFullPath(defaultPath));
        }

        return folders.OrderBy(f => f).ToList();
    }

    public DownloadJobDto EnqueueDownload(long chatId, int messageId, string fileName, string baseFolder, string? subFolder)
    {
        EnsureConnected();

        var allowed = GetAllowedBaseFolders();
        var fullBase = Path.GetFullPath(baseFolder);
        if (!allowed.Any(a => string.Equals(a, fullBase, StringComparison.OrdinalIgnoreCase)))
        {
            throw new UnauthorizedAccessException("Base folder is not allowed.");
        }

        var targetDir = fullBase;
        if (!string.IsNullOrWhiteSpace(subFolder))
        {
            var sanitized = subFolder.Replace("..", string.Empty).Trim('/', '\\', ' ');
            if (!string.IsNullOrWhiteSpace(sanitized))
            {
                targetDir = Path.GetFullPath(Path.Combine(fullBase, sanitized));
                if (!targetDir.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException("Invalid subfolder path.");
                }
            }
        }

        Directory.CreateDirectory(targetDir);
        var safeFileName = Path.GetFileName(fileName);
        var destinationPath = Path.Combine(targetDir, safeFileName);

        var job = new DownloadJobDto
        {
            ChatId = chatId,
            MessageId = messageId,
            FileName = safeFileName,
            DestinationPath = destinationPath,
            Status = "Queued",
            Progress = 0
        };

        _jobs[job.Id] = job;
        _downloadQueue.Writer.TryWrite(job);
        return job;
    }

    public List<DownloadJobDto> GetDownloads() =>
        _jobs.Values.OrderByDescending(j => j.Status == "Downloading").ToList();

    private async Task ProcessDownloadQueueAsync()
    {
        await foreach (var job in _downloadQueue.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
        {
            try
            {
                job.Status = "Downloading";
                var chats = await _client!.Messages_GetAllChats().ConfigureAwait(false);
                if (!chats.chats.TryGetValue(job.ChatId, out var chat))
                {
                    throw new InvalidOperationException("Chat not found.");
                }

                var msgs = chat is TL.Channel channel
                    ? await _client.Channels_GetMessages(channel, new InputMessageID { id = job.MessageId }).ConfigureAwait(false)
                    : await _client.Messages_GetMessages(new InputMessageID { id = job.MessageId }).ConfigureAwait(false);
                var msg = msgs.Messages.OfType<Message>().FirstOrDefault();
                if (msg?.media is not MessageMediaDocument { document: Document doc })
                {
                    throw new InvalidOperationException("Document not found in message.");
                }

                await using (var fs = File.Create(job.DestinationPath))
                {
                    await _client.DownloadFileAsync(doc, fs, progress: (downloaded, total) =>
                    {
                        if (total > 0)
                        {
                            job.Progress = Math.Round((double)downloaded / total * 100, 1);
                        }
                    }).ConfigureAwait(false);
                }

                job.Progress = 100;
                job.Status = "Completed";
                _logger.LogInformation("Downloaded {File} to {Path}", job.FileName, job.DestinationPath);

                if (Plugin.Instance?.Configuration.TriggerLibraryScan ?? true)
                {
                    await _libraryManager.ValidateMediaLibrary(new Progress<double>(), CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                job.Status = "Failed";
                job.Error = ex.Message;
                _logger.LogError(ex, "Failed downloading {File}", job.FileName);
            }
        }
    }

    private void EnsureConnected()
    {
        if (_client == null || _state != TelegramAuthState.Connected)
        {
            throw new InvalidOperationException("Telegram is not connected. Please log in first.");
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        _client?.Dispose();
    }
}
