using System;

namespace Jellyfin.Plugin.TelegramDownloader.Services;

public enum TelegramAuthState
{
    Disconnected,
    Connecting,
    WaitingForCode,
    WaitingForPassword,
    Connected,
    Error
}

public class TelegramStatusDto
{
    public string State { get; set; } = "Disconnected";
    public string? UserName { get; set; }
    public string? ErrorMessage { get; set; }
}

public class ChatDto
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
}

public class SearchResultDto
{
    public long ChatId { get; set; }
    public string ChatTitle { get; set; } = string.Empty;
    public int MessageId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime Date { get; set; }
    public string Caption { get; set; } = string.Empty;
}

public class DownloadJobDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public long ChatId { get; set; }
    public int MessageId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public string Status { get; set; } = "Queued"; // Queued, Downloading, Completed, Failed
    public double Progress { get; set; }
    public string? Error { get; set; }
}
