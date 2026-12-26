using System.Collections.Generic;
using System.Threading.Tasks;
using Jellyfin.Plugin.TelegramDownloader.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.TelegramDownloader.Api;

[ApiController]
[Route("TelegramDownloader")]
[Authorize(Policy = "RequiresElevation")]
public class TelegramController : ControllerBase
{
    private readonly TelegramService _telegram;

    public TelegramController(TelegramService telegram)
    {
        _telegram = telegram;
    }

    [HttpGet("Status")]
    public ActionResult<TelegramStatusDto> GetStatus() => Ok(_telegram.GetStatus());

    public record StartLoginRequest(int ApiId, string ApiHash, string PhoneNumber);

    [HttpPost("Auth/Start")]
    public async Task<IActionResult> StartLogin([FromBody] StartLoginRequest req)
    {
        await _telegram.StartLoginAsync(req.ApiId, req.ApiHash, req.PhoneNumber).ConfigureAwait(false);
        return Ok(_telegram.GetStatus());
    }

    public record AuthInputRequest(string Value);

    [HttpPost("Auth/Input")]
    public IActionResult SubmitAuthInput([FromBody] AuthInputRequest req)
    {
        _telegram.SubmitAuthInput(req.Value);
        return Ok(_telegram.GetStatus());
    }

    [HttpGet("Chats")]
    public async Task<ActionResult<List<ChatDto>>> GetChats()
    {
        var chats = await _telegram.GetChatsAsync().ConfigureAwait(false);
        return Ok(chats);
    }

    [HttpGet("Search")]
    public async Task<ActionResult<List<SearchResultDto>>> Search([FromQuery] string query, [FromQuery] long? chatId = null)
    {
        var results = await _telegram.SearchAsync(query ?? string.Empty, chatId).ConfigureAwait(false);
        return Ok(results);
    }

    [HttpGet("Folders")]
    public ActionResult<List<string>> GetFolders() => Ok(_telegram.GetAllowedBaseFolders());

    public record DownloadRequest(long ChatId, int MessageId, string FileName, string BaseFolder, string? SubFolder);

    [HttpPost("Download")]
    public ActionResult<DownloadJobDto> EnqueueDownload([FromBody] DownloadRequest req)
    {
        var job = _telegram.EnqueueDownload(req.ChatId, req.MessageId, req.FileName, req.BaseFolder, req.SubFolder);
        return Ok(job);
    }

    [HttpGet("Downloads")]
    public ActionResult<List<DownloadJobDto>> GetDownloads() => Ok(_telegram.GetDownloads());
}
