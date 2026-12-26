using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.TelegramDownloader.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    public int ApiId { get; set; }

    public string ApiHash { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;

    public string DefaultDownloadPath { get; set; } = string.Empty;

    public bool TriggerLibraryScan { get; set; } = true;
}
