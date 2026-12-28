# ⁕ how to fork and edit ⁕

<sub>✧ where everything is, and how to make your own version (ง •̀ω•́)ง✧</sub>

Only want new colors, hovers or sounds? A [plugin](plugins.md) is easier and needs no code. This page is for changing the app itself.

- [what you need](#-what-you-need)
- [get it running](#-get-it-running)
- [where to find what](#-where-to-find-what)
- [add your own things](#-add-your-own-things)
- [make the fork yours](#-make-the-fork-yours)
- [how to publish](#-how-to-publish)

---

## ✦ what you need

| Tool | Version | Note |
|------|---------|------|
| Windows | 10 (1809) or 11, 64-bit | |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0 | the SDK, not only the runtime |
| [Windows App SDK runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) | 2.7 | to run it from the code. the finished installer has it inside |
| [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/) | any newer one | usually already on Windows |

Everything else is downloaded by the first build.

---

## ⋆ get it running

**Visual Studio:** open `leaftube.sln`, set platform to **x64**, pick the **leaftube** profile, then <kbd>F5</kbd>. This app runs unpackaged, so do not use a Package / MSIX profile.

- Close (if u have it running ofc) an open leaftube first, also from the tray. Only one can run at a time.
- Started from the code, it uses `configs/settings.json`. Ur own discord app id from the [Discord Developer Portal](https://discord.com/developers/applications) goes there, in `applicationId`. An installed leaftube uses `%APPDATA%\leaftube\settings.json`.
- Something broke? Look into `%LOCALAPPDATA%\leaftube\error.log`.

---

## 🌸 where to find what

leaftube has two halves:

- **What you see** is a native window. It asks YouTube for data and draws every page itself.
- **What you hear** is a hidden YouTube Music page. The app presses play there with small scripts.

[`MainWindow.xaml`](../MainWindow.xaml) is the layout and [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) connects everything. That file is long, so search it for the names below.

<details>
<summary><b>start of the app</b></summary>

| File | What is in it |
|------|---------------|
| [`Program.cs`](../Program.cs) | the very first code. `Main` lets only one leaftube run and installs a downloaded update |
| [`App.xaml.cs`](../App.xaml.cs) | `OnLaunched` loads the settings and opens the window. `ProtocolRegistration` sets up `leaf://` links |
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `InitializeWebViewAsync` starts the hidden player and fills in the settings. `StartTimers` starts everything that repeats |

</details>

<details>
<summary><b>pages in general</b></summary>

Every page goes the same way: load, read, draw.

| File | What is in it |
|------|---------------|
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `OpenNativePageAsync` opens a page, `ShowCatalogPageAsync` puts it on screen |
| [`InnerTubeCatalogService.cs`](../Core/Catalog/InnerTubeCatalogService.cs) | `LoadPageAsync` picks what to ask YouTube for |
| [`InnerTubeClient.cs`](../Core/Catalog/InnerTubeClient.cs) | sends the requests |
| [`InnerTubeParser.cs`](../Core/Catalog/InnerTubeParser.cs) | turns the answers into pages. start here when YouTube changed something and a page is empty |
| [`CatalogModels.cs`](../Models/CatalogModels.cs) | what a page, card and song are made of |
| [`PageCacheService.cs`](../Core/Catalog/PageCacheService.cs) | remembers pages, so they open right away |
| [`NativePageRenderer.cs`](../UI/Helpers/NativePageRenderer.cs) | `RenderPage` draws the page |
| [`PageMessage.cs`](../UI/Helpers/PageMessage.cs) | what empty and broken pages show |

</details>

<details>
<summary><b>home page</b></summary>

| File | What is in it |
|------|---------------|
| [`NativePageRenderer.cs`](../UI/Helpers/NativePageRenderer.cs) | `CreateHomeHeader` draws the avatar, greeting and playlists |
| [`HomeShelfRenderer.cs`](../UI/Helpers/HomeShelfRenderer.cs) | `Render` draws the rows, `CreateCard` one cover |
| [`PlaylistFan.cs`](../UI/Helpers/PlaylistFan.cs) | the playlists that slide out |
| [`BannerBackdrop.cs`](../UI/Helpers/BannerBackdrop.cs) | the picture behind the top |
| [`HomePicture.cs`](../Core/Settings/HomePicture.cs) | the users own picture |
| [`InnerTubeCatalogService.cs`](../Core/Catalog/InnerTubeCatalogService.cs) | `LoadRecommendationsAsync` loads what YouTube recommends |

</details>

<details>
<summary><b>library, playlists and albums</b></summary>

| File | What is in it |
|------|---------------|
| [`NativePageRenderer.cs`](../UI/Helpers/NativePageRenderer.cs) | `CreateLibraryTabs` draws the library tabs, `CreateDetailHeader` the top of a playlist or album, `CreatePlaylistTrackGrid` its songs |
| [`PlaylistService.cs`](../Core/Catalog/PlaylistService.cs) | adds, removes and moves songs in your playlists |
| [`PlaylistSongs.cs`](../Core/Catalog/PlaylistSongs.cs) | knows which songs are in which playlist |
| [`SavedLibrary.cs`](../Core/Session/SavedLibrary.cs) | keeps the library on this computer |
| [`TrackReorderController.cs`](../UI/Helpers/TrackReorderController.cs) | dragging songs to a new place |
| [`MainWindow.PlayerMenus.cs`](../MainWindow.PlayerMenus.cs) | the menu that adds a song to a playlist |

</details>

<details>
<summary><b>search and channels</b></summary>

| File | What is in it |
|------|---------------|
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `OnSearchKeyDown` starts a search, `OnProfileTabClicked` changes the tab of a channel |
| [`InnerTubeParser.cs`](../Core/Catalog/InnerTubeParser.cs) | `ParseSearch` and `ParseBrowse` read the results |
| [`NativePageRenderer.cs`](../UI/Helpers/NativePageRenderer.cs) | `CreateSearchTabs`, `CreateProfileHeader` and `CreateProfileTabs` draw them |

</details>

<details>
<summary><b>player: song, volume, queue</b></summary>

| File | What is in it |
|------|---------------|
| [`MainWindow.xaml`](../MainWindow.xaml) | `PlayerBarBorder` is the bar at the bottom, `PlayerPageHost` the page of the current song |
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `PlayHrefAsync` plays a song, `PlayNextTrackAsync` goes on, `RenderQueue` draws the queue |
| [`YoutubePlayerService.cs`](../Core/Playback/YoutubePlayerService.cs) | play, pause, seek and volume of the hidden player |
| [`SongLoader.cs`](../Core/Playback/SongLoader.cs) | starts a song |
| [`Injections`](../Core/Playback/Injections) | the scripts inside the hidden page: ads, quality, volume, "still listening?" |
| [`WebViewInjectionService.cs`](../Core/Playback/WebViewInjectionService.cs) | loads them. a new script must be added in `InstallAsync` |
| [`AdBlockService.cs`](../Core/Session/AdBlockService.cs) | blocks ad addresses |
| [`WaveBarRenderer.cs`](../UI/Helpers/WaveBarRenderer.cs) | the wavy sliders |
| [`LastPlayedStore.cs`](../Core/Playback/LastPlayedStore.cs) | remembers the last song |

</details>

<details>
<summary><b>video</b></summary>

| File | What is in it |
|------|---------------|
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `PreparePlayerSurfaceAsync` switches between video and cover |
| [`VideoSurfaceController.cs`](../UI/Helpers/VideoSurfaceController.cs) | the place of the video in the window |
| [`VideoCornerOverlay.cs`](../UI/Helpers/VideoCornerOverlay.cs) | the round corners |
| [`VideoQuality.cs`](../Core/Playback/VideoQuality.cs) | the quality list |

</details>

<details>
<summary><b>settings</b></summary>

| File | What is in it |
|------|---------------|
| [`MainWindow.xaml`](../MainWindow.xaml) | `SettingsOverlay`, with one panel for each tab, like `SettingsLookPanel` |
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `ShowSettingsTab` changes the tab, `RenderLookLists` draws the themes, fonts and hovers |
| [`AppSettings.cs`](../Models/AppSettings.cs) | every setting and its first value |
| [`SettingsService.cs`](../Core/Settings/SettingsService.cs) | reads and saves them |
| [`settings-defaults.json`](../configs/settings-defaults.json) | what new users start with |

</details>

<details>
<summary><b>themes, fonts, icons and motion</b></summary>

| File | What is in it |
|------|---------------|
| [`Plugins`](../Plugins) | the built-in themes, one folder with a `theme.css` each |
| [`ThemeTokens.cs`](../UI/Theming/ThemeTokens.cs) | every color name a theme can set |
| [`ThemeService.cs`](../UI/Theming/ThemeService.cs) | `Apply` recolors the app |
| [`LeafTheme.xaml`](../Themes/LeafTheme.xaml) | how buttons, sliders and switches look |
| [`FontHelper.cs`](../UI/Helpers/FontHelper.cs) | the font list. the files are in [`Assets/fonts`](../Assets/fonts) |
| [`LeafIcon.cs`](../UI/Controls/LeafIcon.cs) | draws the icons from [`Assets/icons/svg`](../Assets/icons/svg) |
| [`SliderHandles.cs`](../UI/Controls/SliderHandles.cs) | the slider handle list |
| [`HoverMotionRegistry.cs`](../UI/Helpers/HoverMotionRegistry.cs) | the built-in hovers |
| [`MotionHelper.cs`](../UI/Helpers/MotionHelper.cs) | all other animations |
| [`AcrylicBackdrop.cs`](../UI/Helpers/AcrylicBackdrop.cs) | the see-through window |

</details>

<details>
<summary><b>account and login</b></summary>

| File | What is in it |
|------|---------------|
| [`LoginWindow.xaml.cs`](../UI/LoginWindow.xaml.cs) | the window with Google own login page |
| [`MainWindow.xaml.cs`](../MainWindow.xaml.cs) | `ShowLoginAsync` opens it, `RefreshAccountAsync` loads the account |
| [`AccountSession.cs`](../Core/Session/AccountSession.cs) | which account is signed in |
| [`AccountActionService.cs`](../Core/Catalog/AccountActionService.cs) | likes, saves and subscribes |

</details>

<details>
<summary><b>discord, links, taskbar, tray and updates</b></summary>

| File | What is in it |
|------|---------------|
| [`DiscordService.cs`](../Core/Discord/DiscordService.cs) | talks to discord |
| [`DiscordActivityHelper.cs`](../Core/Discord/DiscordActivityHelper.cs) | what your status shows |
| [`DeepLinkHelper.cs`](../Core/Links/DeepLinkHelper.cs) | reads `leaf://` links |
| [`TaskbarPlayer`](../Plugins/TaskbarPlayer) | the small player in the taskbar |
| [`MediaControlsService.cs`](../Core/MediaControls/MediaControlsService.cs) | media keys and the buttons on the taskbar preview |
| [`TrayService.cs`](../Core/Tray/TrayService.cs) | the tray icon |
| [`UpdateService.cs`](../Core/Updates/UpdateService.cs) | finds and installs updates |

</details>

---

## ✦ add your own things

| I want to add | Do this |
|---------------|---------|
| a theme | copy a theme folder in `Plugins`, and change `id` and `name` in its `plugin.json` |
| a font | put the file in `Assets/fonts` and add a line to `Fonts` in `FontHelper.cs` |
| a slider handle | put an svg in `Assets/icons/svg` and add a line to `All` in `SliderHandles.cs` |
| a setting | add it to `AppSettings.cs` and `settings-defaults.json`, then its switch to `MainWindow.xaml` |
| a bigger feature | make a class like the [taskbar player](plugins.md#-new-buttons-pages-and-windows) |

---

## 🌸 make the fork yours

Do this **before you give your version to anyone**. Otherwise it looks for updates in the original leaftube and replaces itself with it.

| Change | Where |
|--------|-------|
| your github address, for updates | `RepositoryUrl` in [`UpdateService.cs`](../Core/Updates/UpdateService.cs), and `$repository` in [`release.ps1`](../tools/release.ps1) |
| the id of the installer | `$packageId` in [`release.ps1`](../tools/release.ps1). it must be different from the original |
| name and author in the installer | `--packTitle` and `--packAuthors` in [`release.ps1`](../tools/release.ps1) |
| your github address on the website | `repository` in [`page.js`](../frontend/page.js), and the links in [`index.html`](../frontend/index.html) |
| discord name and picture | make an app in the [Discord Developer Portal](https://discord.com/developers/applications) and put its id in `applicationId` in [`settings-defaults.json`](../configs/settings-defaults.json) |

To run your version next to the original, also change the name `"leaftube"` in [`AppFolder.cs`](../Core/Settings/AppFolder.cs) and [`SettingsService.cs`](../Core/Settings/SettingsService.cs), and `InstanceKey` in [`Program.cs`](../Program.cs). Then they don't share settings and login. `leaf://` links open the one you started last.

---

## ⋆ how to publish

**1.** Make the installer. Use ur own version number, higher than the last one:

```powershell
.\tools\release.ps1 2.0.1
```

<sub>※ if u have problems with this stupid ahhh windows run this instead: ※</sub>

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 2.0.1
```

Nothing is uploaded. The files are in `bin\publish\releases`. In your first release, a warning that there is no earlier version is normal.

**2.** Try `Setup.exe` from that folder.

**3.** On github, open **Releases → Draft a new release**:

- the tag is `v` and the same number, like `v2.0.1`
- attach **every** file from `bin\publish\releases`, updates need them all
- leave **pre-release** off, then press **Publish**

Installed apps find the new version the next time they start (ﾉ◕ヮ◕)ﾉ*:･ﾟ✧

<sub>♡ made something others would like too? open a pull request. any questions? dm on discord `@mntbliss` ♡</sub>
