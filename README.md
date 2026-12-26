# Jellyfin Telegram downloader plugin
### Jellyfin plugin for downloading files from telegram channels and groups and put them in library media folders.

I had been looking for a plugin like this to avoid a whole series of steps whenever my partner, while we were in front of the TV, would ask if I had a specific episode of a TV show or a certain movie. 

Previously, I’d have to search on Telegram from my phone—without even turning on my computer—download the file, create folders, upload it to my NAS, and then wait for Jellyfin to recognize the new media.

I realized that Antigravity could solve this specific problem of mine.
If you have a similar issue, feel free to use it.

I didn’t write a single line of code—I envy those who can—but it works, and it solves my problem.

### Installation

1) Create a folder in your plugin folder named "jellyfin-telegram-downloader"

2) Copy all "out" folder files inside the "jellyfin-telegram-downloader" folder. (all other folders and files in the repo are needed if you want to modify and compile your version).

3) Restart Jellyfin

### Configuration

1) Insert your API ID and API hash (from my.telegram.org), telephone number, then save and connect. Next time it will connect to Telegram automatically.
2) Search, select library and eventually create a subfolder (or something like series_name/s1/), and download.
3) At the end, Jellyfin will rescan library for new media.
