using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.TelegramDownloader.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.TelegramDownloader;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public override string Name => "Telegram Downloader";

    public override Guid Id => Guid.Parse("a7b8c9d0-1234-4567-89ab-cdef01234567");

    public override string Description => "Search and download media files from Telegram channels and groups directly into Jellyfin libraries.";

    public static Plugin? Instance { get; private set; }

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}.Configuration.configPage.html",
                    GetType().Namespace),
                EnableInMainMenu = true,
                MenuSection = "server",
                MenuIcon = "cloud_download"
            }
        };
    }
}
