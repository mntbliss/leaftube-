<sub>✧ common issues (´・ω・\`) ✧</sub>

> [!CAUTION]
> If you have any trouble opening a **RELEASE** app:
> - Delete previous versions
> - Restart your PC if an old electron or leaftube process is still running

## I highly suggest opening Github Issues and check for your Issue (it might be WIP already), if not - please create one! Here is the example of a ticket:
```
`OS:` Windows 11 (build 26200.8037)
`.NET version (dotnet --version):` 10.0.x
`Bug description:` Options are not opening after restart
`Steps to reproduce error:` Open app -> open settings
`Actual result:` settings overlay stays hidden
`Wanted result:` settings overlay opens
`Settings:` `(not needed)`
```


## ✦ WinUI app won’t start

-   Install the **.NET 10 SDK**, **Windows App SDK runtime**, and **WebView2 runtime**
-   Run `dotnet restore leaftube.csproj`
-   Run `dotnet run --project leaftube.csproj -p:Platform=x64`

---

## ✦ blank / white youtube view

-   Wait a few seconds for YouTube Music to load
-   Check **configs/settings.json** → **youtubeMusic.url** is valid
-   Confirm WebView2 runtime is installed

---

## ✦ discord rich presence not showing

-   In app: open **settings** and turn **Discord Rich Presence** on
-   Put your app’s **Application ID** from the [Discord Developer Portal](https://discord.com/developers/applications) into **discordRichPresence.applicationId**
-   Restart the app after changing settings
-   Discord desktop must be running

---

## 🌸 other

-   **Audio / playback:** comes from YouTube Music in the embedded WebView2; if it doesn’t play, check the URL and your network
-   **Close button:** hides to tray. use tray → exit to quit
-   **Crashes:** try deleting **configs/settings.json** (it will be recreated from defaults)

<sub>♡ still stuck? open an issue with those fields or dm in discord `@mntbliss`: ♡</sub>
