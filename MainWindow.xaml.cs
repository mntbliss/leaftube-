using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;

using leaftube.Models;
using leaftube.Plugins;

using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;

namespace leaftube;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService settingsService = App.SettingsService;
    private readonly WebViewInjectionService injectionService = new();
    private readonly CatalogScrapeService catalogScrapeService = new();
    private readonly PageCacheService pageCacheService = new();
    private readonly InnerTubeClient innerTubeClient = new();
    private readonly InnerTubeCatalogService innerTubeCatalog;
    private readonly NavigationUiService navigationUi;
    private readonly SearchUiService searchUi;
    private readonly CatalogPageUiService catalogPageUi = new();
    private readonly QueueUiService queueUi;
    private readonly ShellUiService shellUi = new();
    private readonly PlayerPageUiService playerPageUi = new();
    private readonly SettingsUiService settingsUi = new();
    private readonly LoginUiService loginUi = new();
    private readonly NativePageRenderer nativePageRenderer = new();
    private readonly CoverArtController miniCoverController = new();
    private readonly CoverArtController playerCoverController = new();
    private readonly WebViewSessionService webViewSessionService = App.WebViewSession;
    private YoutubePlayerService? playerService;
    private YoutubePlayerService? catalogNavService;
    private HiddenSessionService? hiddenSessionService;
    private YoutubeChannelVideoService? channelVideoService;
    private YoutubeWatchPlayerService? youtubeWatchPlayer;
    private WebView2? catalogWebView;
    private WebView2? youtubeBrowseWebView;
    private WebView2? youtubePlayerWebView;
    private CoreWebView2Environment? webViewEnvironment;
    private readonly VideoSurfaceController videoSurfaceController = new();
    private readonly TrackReorderController trackReorderController = new();
    private DispatcherTimer? youtubeUnloadTimer;
    private bool youtubePlayerActive;
    private DateTime youtubeIdleSinceUtc = DateTime.MinValue;
    private string accountName = "";
    private string accountAvatarUrl = "";
    private bool playlistLocallyReordered;
    private readonly Dictionary<string, List<string>> localTrackOrders = new(StringComparer.OrdinalIgnoreCase);
    private string settingsReturnSection = "home";
    private string settingsReturnUrl = "https://music.youtube.com/";
    private LoginWindow? loginWindow;
    private readonly PlayerBarController playerBarController = new();
    private DiscordService? discordService;
    private readonly PluginHost pluginHost = new();
    private TrayService? trayService;
    private MediaControlsService? mediaControlsService;
    private DispatcherTimer? pollTimer;
    private DispatcherTimer? keepAliveTimer;
    private DispatcherTimer? webViewHideTimer;
    private string lastDiscordPresenceKey = "";
    private DispatcherTimer? waveTimer;
    private DispatcherTimer? barMotionTimer;
    private DispatcherTimer? videoLayoutTimer;
    private double progressTarget;
    private double volumeTarget = 0.5;
    private string lastProgressVideoId = "";
    private readonly WaveBarRenderer waveBarRenderer = new();
    private readonly VideoCornerOverlay videoCornerOverlay = new();
    private string settingsTab = "look";
    private double settingsWavePhase;
    private bool isWebViewReady;
    private bool isWindowActive = true;
    private bool isLoginVisible;
    private bool isPlayerPageVisible;
    private bool isThemeRevealAnimating;
    private string currentSection = "home";
    private string currentUrl = "https://music.youtube.com/";
    private string libraryTab = "playlists";
    private string searchTab = "all";
    private string profileTab = "videos";
    private string playerReturnSection = "home";
    private string playerReturnUrl = "https://music.youtube.com/";
    private NowPlaying? lastNowPlaying;
    private IntPtr subclassId = 1;
    private CatalogPage? currentPage;
    private readonly Stack<NativeRoute> history = new();
    private string lastQueueSignature = "";
    private string lastQueueVideoId = "";
    private int lastQueueCount;
    private const int MaxQueueRetries = 8;
    private const double QueueAdvanceWindowSeconds = 3;
    private string handledEndVideoId = "";
    private readonly LastPlayedStore lastPlayedStore = new();
    private NowPlaying? songToResume;
    private const int PlayerReadyAttempts = 100;
    private const int PlayerReadyDelayMs = 150;
    private string queueLoadingVideoId = "";
    private int queueRefreshAttempts;
    private int pageLoadGeneration;
    private bool? lastAppliedVideoSurface;
    private bool? lastToggleShowsVideo;
    private bool isVideoSurfaceReady;
    private bool isPreparingPlayerSurface;
    private bool isPlayerRevealAnimating;
    private int playerSurfaceGeneration;
    private string optimisticVideoId = "";
    private DateTime optimisticUntilUtc = DateTime.MinValue;
    private readonly List<CatalogTrack> lastQueueTracks = [];
    private bool queueLocallyReordered;
    private bool playlistQueueOwned;
    private string activePlaylistId = "";
    private string activePlaylistKey = "";
    private bool isPreparingPlayerOpen;
    private bool playerRevealVideoShown;
    private bool isSwappingPlayerVideo;
    private bool isQueueAutoScrolling;
    private DateTime lastUserQueueScrollUtc = DateTime.MinValue;
    private DateTime lastAutoscrollUtc = DateTime.MinValue;
    private string lastAutoscrollVideoId = "";

    public MainWindow()
    {
        innerTubeCatalog = new InnerTubeCatalogService(innerTubeClient);
        navigationUi = new NavigationUiService(innerTubeCatalog, pageCacheService);
        searchUi = new SearchUiService(navigationUi);
        queueUi = new QueueUiService(innerTubeCatalog);
        InitializeComponent();
        Title = "leaftube";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarHost);
        ThemePluginService.CaptureDefaults();
        HoverMotionRegistry.Reload();
        HoverMotionRegistry.Select(settingsService.Settings.Window.HoverMotion);
        ApplyTheme(settingsService.Settings.Window.Theme);
        ApplyFont(settingsService.Settings.Window.FontFamily);
        ApplyDefaultPlayerArt();
        StartWaveMotion();
        AttachRailMotion();

        var appWindow = WindowInterop.GetAppWindow(this);
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath)) appWindow.SetIcon(iconPath);
        ApplyWindowSize(appWindow);
        appWindow.Changed += OnAppWindowChanged;
        appWindow.Closing += OnAppWindowClosing;

        Activated += OnActivated;
        Closed += OnClosed;
        YoutubeWebView.Loaded += OnWebViewLoaded;
        ContentHost.SizeChanged += (_, _) => SyncVideoSurfaceLayout();
        VideoFrame.SizeChanged += (_, _) => SyncVideoSurfaceLayout();
        PlayerStage.SizeChanged += (_, _) => SyncVideoSurfaceLayout();
        PlayerPageHost.SizeChanged += (_, _) => SyncVideoSurfaceLayout();
        QueueScrollViewer.ViewChanged += OnQueueScrollViewerViewChanged;
        QueueScrollViewer.PointerWheelChanged += OnQueueScrollViewerPointerWheelChanged;
        trackReorderController.Attach(NativePageScrollViewer);
        trackReorderController.Attach(QueueScrollViewer);
        trackReorderController.PreviewHost = DragPreviewLayer;
        trackReorderController.GetBrush = GetThemeBrush;
        trackReorderController.IsPlayerPageVisible = () => isPlayerPageVisible;
        trackReorderController.FindRoot = () => isPlayerPageVisible ? QueueHost : NativePageContent;
        trackReorderController.SetScrollEnabled = enabled =>
        {
            QueueScrollViewer.VerticalScrollMode = enabled ? ScrollMode.Enabled : ScrollMode.Disabled;
            NativePageScrollViewer.VerticalScrollMode = enabled ? ScrollMode.Enabled : ScrollMode.Disabled;
        };
        trackReorderController.ReorderRequested += OnTrackReorderRequested;
        RootGrid.PointerPressed += OnRootPointerPressed;
        UiSoundPlayer.Volume = settingsService.Settings.YoutubeMusic.UiSoundVolume;
    }

    public void HandleLeafUrl(string leafUrl)
    {
        var parsed = DeepLinkHelper.ParseLeafProtocolUrl(leafUrl);
        if (parsed is null) return;
        ShowFromTray();
        _ = NavigateAndSeekAsync(parsed.TargetUrl, parsed.Seconds);
    }

    private void ApplyWindowSize(AppWindow appWindow)
    {
        var windowSettings = settingsService.Settings.Window;
        var width = windowSettings.Width < 900 ? 1280 : windowSettings.Width;
        var height = windowSettings.Height < 600 ? 800 : windowSettings.Height;
        appWindow.Resize(new SizeInt32(width, height));
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = windowSettings.MinWidth > 0 ? windowSettings.MinWidth : 960;
            presenter.PreferredMinimumHeight = windowSettings.MinHeight > 0 ? windowSettings.MinHeight : 640;
            presenter.IsAlwaysOnTop = false;
        }

        ApplyTitleBarButtonColors();
    }

    private async void OnWebViewLoaded(object sender, RoutedEventArgs e)
    {
        YoutubeWebView.Loaded -= OnWebViewLoaded;
        await InitializeWebViewAsync();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        isWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
        mediaControlsService?.EnsureThumbnailButtons();
        UpdatePollInterval();
        if (ShouldShowWebViewSurface())
            SyncVideoSurfaceLayout();
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
        ShowLastPlayedSong();
        var userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "WebView2");
        Directory.CreateDirectory(userDataFolder);
        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = "--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --autoplay-policy=no-user-gesture-required",
        };
        var environment = await CoreWebView2Environment.CreateWithOptionsAsync(null, userDataFolder, options);
        webViewEnvironment = environment;
        var core = await webViewSessionService.PrepareAsync(YoutubeWebView, environment, enableContextMenus: true);
        ApplyWebViewBackground();
        SetWebViewHostMode(WebViewHostMode.Hidden);

        injectionService.IsDarkTheme = IsDarkTheme();
        injectionService.IsVideoSurfaceEnabled = false;
        injectionService.IsVideoModeWanted = settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        await injectionService.InstallAsync(YoutubeWebView, settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture);
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
        core.ScriptDialogOpening += OnScriptDialogOpening;
        core.NewWindowRequested += OnNewWindowRequested;
        core.Navigate(settingsService.Settings.YoutubeMusic.Url);

        playerService = new YoutubePlayerService(YoutubeWebView);
        hiddenSessionService = new HiddenSessionService(YoutubeWebView, YoutubeWebView, playerService, playerService, catalogScrapeService);
        hiddenSessionService.HasCompletedFirstNavigation = true;
        if (YoutubeWebView.CoreWebView2 is not null)
            await innerTubeClient.CopyCookiesAsync(YoutubeWebView.CoreWebView2);
        pageCacheService.SetStaleMinutes(settingsService.Settings.Developer.PageCacheStaleMinutes);
        playerService.RememberVolume(settingsService.Settings.YoutubeMusic.VolumeLevel, settingsService.Settings.YoutubeMusic.IsMuted);
        await playerService.SetVolumeAsync(settingsService.Settings.YoutubeMusic.VolumeLevel);
        await playerService.SetMutedAsync(settingsService.Settings.YoutubeMusic.IsMuted);
        await pluginHost.LoadAsync(settingsService.Settings.DiscordRichPresence, YoutubeWebView);
        discordService = (pluginHost.Find("discord") as DiscordPlugin)?.Service;
        RenderPluginList();

        trayService = new TrayService(this, ShowFromTray, QuitApp);
        trayService.Create();

        mediaControlsService = new MediaControlsService(this, OnMediaPlayPause, OnMediaNext, OnMediaPrevious);
        mediaControlsService.Initialize();
        KeepSubclassAlive();

        playerBarController.IsSyncing = true;
        VolumeSlider.Value = settingsService.Settings.YoutubeMusic.VolumeLevel;
        SettingsVolumeSlider.Value = settingsService.Settings.YoutubeMusic.VolumeLevel;
        volumeTarget = settingsService.Settings.YoutubeMusic.VolumeLevel;
        VideoModeToggle.IsOn = settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        QueueAutoscrollToggle.IsOn = settingsService.Settings.YoutubeMusic.IsQueueAutoscrollEnabled;
        QueueAutoscrollResumeSlider.Value = Math.Clamp(settingsService.Settings.YoutubeMusic.QueueAutoscrollResumeSeconds, 5, 120);
        QueueAutoscrollResumeText.Text = ((int)QueueAutoscrollResumeSlider.Value) + "s";
        UiSoundVolumeSlider.Value = Math.Clamp(settingsService.Settings.YoutubeMusic.UiSoundVolume, 0, 1);
        UiSoundPlayer.Volume = settingsService.Settings.YoutubeMusic.UiSoundVolume;
        AutoplaySettingsToggle.IsOn = settingsService.Settings.YoutubeMusic.IsAutoplayEnabled;
        LoopIcon.Icon = settingsService.Settings.YoutubeMusic.RepeatMode.IconName();
        GreetingBox.Text = settingsService.Settings.Home.GreetingTemplate;
        ShowHomePlaylistsToggle.IsOn = settingsService.Settings.Home.ShowHomePlaylists;
        YoutubeUnloadSlider.Value = Math.Clamp(settingsService.Settings.YoutubeMusic.YoutubePlayerUnloadMinutes, 0, 30);
        YoutubeUnloadText.Text = ((int)YoutubeUnloadSlider.Value) + "m";
        DiscordEnabledToggle.IsOn = settingsService.Settings.DiscordRichPresence.IsEnabledByDefault;
        DiscordWatchTextBox.Text = settingsService.Settings.DiscordRichPresence.WatchButtonText;
        DiscordListenTextBox.Text = settingsService.Settings.DiscordRichPresence.ListenButtonText;
        DiscordCustomTextBox.Text = settingsService.Settings.DiscordRichPresence.CustomButtonText;
        DiscordCustomUrlBox.Text = settingsService.Settings.DiscordRichPresence.CustomButtonUrl;
        DeveloperConsoleToggle.IsOn = settingsService.Settings.Developer.IsDeveloperConsoleEnabled;
        PollIntervalSlider.Value = Math.Clamp(settingsService.Settings.YoutubeMusic.PollIntervalMs, 250, 2000);
        CacheStaleSlider.Value = Math.Clamp(settingsService.Settings.Developer.PageCacheStaleMinutes, 1, 120);
        KeepAliveSlider.Value = Math.Clamp(settingsService.Settings.Developer.KeepAliveIntervalSeconds, 4, 60);
        ShowSettingsTab("look");
        RenderLookLists();
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
        UpdatePlayerModeToggle(animate: false);
        UpdateAutoplayToggle();
        playerBarController.IsSyncing = false;

        StartTimers();
        isWebViewReady = true;
        await RefreshAccountAvatarAsync();
        await OpenNativePageAsync("home", "https://music.youtube.com/", pushHistory: false);
        }
        catch (Exception ex)
        {
            ErrorLog.Write("init", ex);
        }
    }

    private void StartTimers()
    {
        pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(250, settingsService.Settings.YoutubeMusic.PollIntervalMs)) };
        pollTimer.Tick += async (_, _) => await PollPlaybackAsync();
        pollTimer.Start();

        keepAliveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(4, settingsService.Settings.Developer.KeepAliveIntervalSeconds)) };
        keepAliveTimer.Tick += async (_, _) =>
        {
            if (playerService is not null) await playerService.KeepAliveAsync();
        };
        keepAliveTimer.Start();

        youtubeUnloadTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        youtubeUnloadTimer.Tick += async (_, _) => await MaybeUnloadYoutubePlayerAsync();
        youtubeUnloadTimer.Start();

        webViewHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        webViewHideTimer.Tick += (_, _) =>
        {
            if (!ShouldShowWebViewSurface())
            {
                ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
                videoCornerOverlay.Hide();
            }
            else
                ShowVideoWindows();
        };
        webViewHideTimer.Start();

        barMotionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        barMotionTimer.Tick += (_, _) => TickBarMotion();
        barMotionTimer.Start();

        videoLayoutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        videoLayoutTimer.Tick += (_, _) =>
        {
            if (!ShouldShowWebViewSurface()) return;
            ShowVideoWindows();
            if (!isPreparingPlayerSurface)
                _ = ActiveVideoView().ExecuteScriptAsync("typeof window.__leafPinVideoSurface === 'function' && window.__leafPinVideoSurface()");
        };
        videoLayoutTimer.Start();
    }

    private void UpdatePollInterval()
    {
        if (pollTimer is null) return;
        var baseInterval = Math.Max(250, settingsService.Settings.YoutubeMusic.PollIntervalMs);
        var idle = !isWindowActive || lastNowPlaying?.IsPaused == true;
        pollTimer.Interval = TimeSpan.FromMilliseconds(idle ? Math.Max(1200, baseInterval * 3) : baseInterval);
    }

    private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (!YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, isLoginVisible))
            args.Cancel = true;
    }

    private async void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
        if (playerService is not null)
        {
            await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
            await playerService.SetMutedAsync(playerService.LastMuted);
        }
        await pluginHost.ApplyPageAsync();
        if (isLoginVisible)
            await TryFinishLoginAsync();
    }

    private void OnNewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (string.IsNullOrWhiteSpace(args.Uri)) return;
        if (isLoginVisible && YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
        {
            YoutubeWebView.CoreWebView2?.Navigate(args.Uri);
            return;
        }
        if (YoutubeUrlHelper.IsWatchUrl(args.Uri))
            _ = PlayHrefAsync(args.Uri);
        else if (YoutubeUrlHelper.IsYoutubeMusicUrl(args.Uri))
            _ = OpenNativePageAsync(YoutubeUrlHelper.SectionForUrl(args.Uri), args.Uri, pushHistory: true);
    }

    private async Task PollPlaybackAsync()
    {
        if (!isWebViewReady || playerService is null) return;
        var nowPlaying = await ReadNowPlayingAsync();
        if (nowPlaying is null) return;
        if (await ContinueAfterSongEndAsync(nowPlaying)) return;
        if (youtubePlayerActive && !string.IsNullOrWhiteSpace(nowPlaying.Title) && nowPlaying.Title.Contains("unavailable", StringComparison.OrdinalIgnoreCase))
            PageStatusText.Text = "this youtube video cannot play here";
        if (!playerBarController.IsVolumeDragging && nowPlaying.VolumeLevel is double currentVolume && Math.Abs(currentVolume - playerService.LastVolumeLevel) > 0.02)
        {
            if (youtubePlayerActive && youtubeWatchPlayer is not null)
                await youtubeWatchPlayer.SetVolumeAsync(playerService.LastVolumeLevel);
            else
                await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
        }
        if (!string.IsNullOrWhiteSpace(optimisticVideoId) && DateTime.UtcNow < optimisticUntilUtc && lastNowPlaying is not null)
        {
            var playerVideoId = nowPlaying.VideoId;
            nowPlaying.VideoId = lastNowPlaying.VideoId;
            if (!string.IsNullOrWhiteSpace(lastNowPlaying.Title)) nowPlaying.Title = lastNowPlaying.Title;
            if (!string.IsNullOrWhiteSpace(lastNowPlaying.Channel)) nowPlaying.Channel = lastNowPlaying.Channel;
            if (!string.IsNullOrWhiteSpace(lastNowPlaying.ThumbnailUrl)) nowPlaying.ThumbnailUrl = lastNowPlaying.ThumbnailUrl;
            if (!string.Equals(playerVideoId, lastNowPlaying.VideoId, StringComparison.OrdinalIgnoreCase))
                nowPlaying.IsVideo = lastNowPlaying.IsVideo;
        }
        else
        {
            optimisticVideoId = "";
        }
        lastNowPlaying = nowPlaying;
        lastPlayedStore.Track(nowPlaying);
        RefreshMediaIdButton();
        UpdatePlayerUi(nowPlaying);
        await UpdateDiscordPresenceIfChangedAsync(nowPlaying);
        if (mediaControlsService is not null) await mediaControlsService.UpdateAsync(nowPlaying);
        if (isPlayerPageVisible)
        {
            var videoId = nowPlaying.VideoId ?? "";
            if (!string.IsNullOrWhiteSpace(videoId) && videoId != lastQueueVideoId && ToggleShowsVideo() && lastAppliedVideoSurface == true)
                _ = SwapPlayerVideoAsync();
            else if (lastAppliedVideoSurface != IsVideoSurfaceActive()
                || (IsVideoSurfaceActive() && !isVideoSurfaceReady && !isPreparingPlayerSurface))
                ApplyPlayerSurfaceMode();
            UpdatePlayerModeToggle(animate: lastToggleShowsVideo != ToggleShowsVideo());
            if (videoId != lastQueueVideoId)
            {
                queueRefreshAttempts = 0;
                await RefreshQueueAsync();
            }
            else if (lastQueueCount <= 1 && queueLoadingVideoId.Length == 0 && queueRefreshAttempts < MaxQueueRetries)
            {
                queueRefreshAttempts++;
                await RefreshQueueAsync();
            }
            else
            {
                HighlightQueue();
                MaybeAutoscrollQueue();
            }
        }
        UpdatePollInterval();
        await pluginHost.NotifyNativeEventAsync("now-playing", JsonSerializer.Serialize(nowPlaying));
    }

    private async Task<NowPlaying?> ReadNowPlayingAsync()
    {
        if (songToResume is not null) return songToResume;
        if (youtubePlayerActive && youtubeWatchPlayer is not null) return await youtubeWatchPlayer.ReadNowPlayingAsync();
        return playerService is null ? null : await playerService.ReadNowPlayingAsync();
    }

    // Shows the song from last time without loading it. Play loads it at the saved time.
    private void ShowLastPlayedSong()
    {
        songToResume = lastPlayedStore.Load();
        if (songToResume is null) return;
        lastNowPlaying = songToResume;
        UpdatePlayerUi(songToResume);
    }

    private async Task ResumeSongAsync(NowPlaying song)
    {
        // Not paused means play was already pressed and the song is on its way.
        if (!song.IsPaused) return;
        var href = "https://music.youtube.com/watch?v=" + song.VideoId;
        ApplyOptimisticNowPlaying(href, song.Title, song.Channel, thumbnailUrl: null, song.IsVideo);
        await WaitForPlayerAsync();
        if (songToResume != song) return;
        await PlayHrefAsync(href, startSeconds: song.PositionSeconds);
        if (playerService is null || !string.IsNullOrWhiteSpace(await playerService.ReadCurrentVideoIdAsync())) return;
        // The song did not start. Keep it in the bar so play can be pressed again.
        song.IsPaused = true;
        songToResume = song;
    }

    // Right after launch the page is still loading, so play has to wait for it.
    private async Task WaitForPlayerAsync()
    {
        for (var attempt = 0; attempt < PlayerReadyAttempts; attempt++)
        {
            if (isWebViewReady && playerService is not null && await playerService.IsReadyAsync()) return;
            await Task.Delay(PlayerReadyDelayMs);
        }
    }

    private void UpdatePlayerUi(NowPlaying nowPlaying)
    {
        PlayerTitle.Text = nowPlaying.Title ?? string.Empty;
        PlayerChannel.Text = nowPlaying.Channel ?? string.Empty;
        PlayerPageTitle.Text = PlayerTitle.Text;
        PlayerPageChannel.Text = PlayerChannel.Text;
        PlayPauseIcon.Icon = nowPlaying.IsPaused ? "play" : "pause";
        LikeIcon.Opacity = 1;
        LikeIcon.BrushKey = nowPlaying.IsLiked ? "LeafAccentBrush" : "LeafTextBrush";
        MuteIcon.Icon = nowPlaying.IsMuted == true || playerService?.LastMuted == true ? "unmute" : "mute";
        PositionText.Text = FormatTime(nowPlaying.PositionSeconds);
        DurationText.Text = FormatTime(nowPlaying.DurationSeconds);
        if (!playerBarController.IsSeeking && nowPlaying.DurationSeconds > 0)
        {
            progressTarget = Math.Clamp(nowPlaying.PositionSeconds / nowPlaying.DurationSeconds, 0, 1);
            var videoId = nowPlaying.VideoId ?? "";
            if (!string.Equals(videoId, lastProgressVideoId, StringComparison.OrdinalIgnoreCase) || nowPlaying.IsPaused)
            {
                lastProgressVideoId = videoId;
                playerBarController.IsSyncing = true;
                ProgressSlider.Value = progressTarget;
                playerBarController.IsSyncing = false;
                DrawWaveBars();
            }
        }
        if (!playerBarController.IsVolumeDragging && playerService is not null)
            volumeTarget = playerService.LastVolumeLevel;
        if (playerBarController.IsSeeking && nowPlaying.DurationSeconds > 0)
            PositionText.Text = FormatTime(ProgressSlider.Value * nowPlaying.DurationSeconds);
        _ = RefreshAccountAvatarAsync();
        var thumbnailUrl = ResolveNowPlayingThumbnail(nowPlaying);
        if (!string.IsNullOrWhiteSpace(thumbnailUrl))
        {
            var dispatcher = new CoverArtController.DispatcherQueueSafe(DispatcherQueue);
            _ = miniCoverController.SetAsync(PlayerArtFront, PlayerArtBack, thumbnailUrl, dispatcher);
            if (isPlayerPageVisible)
                _ = playerCoverController.SetAsync(PlayerPageArtFront, PlayerPageArtBack, thumbnailUrl, dispatcher);
        }
    }

    private async Task OpenNativePageAsync(string section, string url, bool pushHistory, bool forceRefresh = false)
    {
        if (!isWebViewReady) return;
        var generation = ++pageLoadGeneration;
        if (pushHistory && !string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase))
            history.Push(new NativeRoute { Section = currentSection, Url = currentUrl });

        currentSection = section;
        url = YoutubeUrlHelper.CanonicalizeHref(url);
        if (!string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase))
        {
            playlistLocallyReordered = false;
            if (IsPlaylistOrAlbumUrl(section, url))
                queueLocallyReordered = false;
        }
        currentUrl = url;
        RefreshMediaIdButton();
        if (string.Equals(section, "search", StringComparison.OrdinalIgnoreCase) && pushHistory)
            searchTab = "all";
        isPlayerPageVisible = false;
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        isLoginVisible = false;
        LoginChrome.Visibility = Visibility.Collapsed;
        PageHost.IsHitTestVisible = true;
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Visible;
        SettingsOverlay.Visibility = Visibility.Collapsed;
        PageHost.Visibility = Visibility.Visible;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        if (YoutubeWebView.CoreWebView2 is not null)
            await innerTubeClient.CopyCookiesAsync(YoutubeWebView.CoreWebView2);
        await pluginHost.NotifyNativeEventAsync("page-open", JsonSerializer.Serialize(new { section, url }));
        if (generation != pageLoadGeneration) return;

        var cacheKey = CacheKeyFor(section, url);
        if (!forceRefresh && pageCacheService.TryGet(cacheKey, out var cachedPage, out var isStale) && nativeHasContent(cachedPage) && CachedPageMatchesRequest(cachedPage, url) && HasPlayableCards(cachedPage))
        {
            await ShowCatalogPageAsync(cachedPage, animate: true);
            if (!playlistLocallyReordered && !localTrackOrders.ContainsKey(cacheKey) && isStale)
                _ = RefreshPageInBackgroundAsync(section, url, cacheKey);
            return;
        }
        if (pageCacheService.TryGet(cacheKey, out cachedPage, out _) && (!CachedPageMatchesRequest(cachedPage, url) || !HasPlayableCards(cachedPage)))
            pageCacheService.Invalidate(cacheKey);

        await ShowSkeletonAsync();
        try
        {
            var page = await navigationUi.LoadAsync(section, url, searchTab, cacheKey, forceRefresh: true);
            UpdateInnerTubeDump();
            // The user opened another page while this one was loading.
            if (generation != pageLoadGeneration) return;
            if (!nativeHasContent(page))
            {
                if (pageCacheService.TryGet(cacheKey, out var fallback, out _) && nativeHasContent(fallback) && CachedPageMatchesRequest(fallback, url))
                    await ShowCatalogPageAsync(fallback, animate: true);
                else
                    ShowRetry();
                return;
            }
            page.RequestedHref = url;
            pageCacheService.Set(cacheKey, page);
            await ShowCatalogPageAsync(page, animate: !isPlayerPageVisible && !isPlayerRevealAnimating);
        }
        catch (Exception exception)
        {
            ErrorLog.Write("page " + url, exception);
            if (generation == pageLoadGeneration) ShowRetry();
        }
        finally
        {
            if (!ShouldShowWebViewSurface())
                SetWebViewHostMode(WebViewHostMode.Hidden);
        }
    }

    private async Task RefreshPageInBackgroundAsync(string section, string url, string cacheKey)
    {
        if (playlistLocallyReordered || localTrackOrders.ContainsKey(cacheKey)) return;
        var generation = pageLoadGeneration;
        CatalogPage page;
        try
        {
            page = await innerTubeCatalog.LoadPageAsync(url, searchTab);
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("page refresh " + url, exception);
            return;
        }
        UpdateInnerTubeDump();
        if (!nativeHasContent(page) || !CachedPageMatchesRequest(page, url)) return;
        page.RequestedHref = url;
        pageCacheService.Set(cacheKey, page);
        if (generation == pageLoadGeneration && !isPlayerPageVisible && !isLoginVisible && !CatalogPageContentMatches(currentPage, page))
            await ShowCatalogPageAsync(page, animate: false);
    }

    private async Task ExpandSearchInBackgroundAsync(string url, string cacheKey, int token)
    {
        if (hiddenSessionService is null || !hiddenSessionService.IsCurrent(token)) return;
        await hiddenSessionService.RevealSearchImagesAsync();
        if (!hiddenSessionService.IsCurrent(token)) return;
        var page = currentPage is not null && string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase)
            ? currentPage
            : await hiddenSessionService.LoadPageAsync(url, token);
        if (!hiddenSessionService.IsCurrent(token) || !nativeHasContent(page)) return;
        page = await hiddenSessionService.ExpandSearchPageAsync(url, page, token);
        if (!hiddenSessionService.IsCurrent(token) || !nativeHasContent(page)) return;
        for (var attempt = 0; attempt < 6 && !HiddenSessionService.SearchPageHasArt(page) && hiddenSessionService.IsCurrent(token); attempt++)
        {
            await hiddenSessionService.RevealSearchImagesAsync();
            await Task.Delay(120);
            var rescrape = await catalogScrapeService.ScrapeAsync(CatalogView, url);
            if (nativeHasContent(rescrape)) page = rescrape;
        }
        if (!hiddenSessionService.IsCurrent(token)) return;
        page.RequestedHref = url;
        if (HiddenSessionService.SearchPageHasArt(page))
            pageCacheService.Set(cacheKey, page);
        if (string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase) && !isPlayerPageVisible && !isLoginVisible)
            await ShowCatalogPageAsync(page, animate: false);
    }

    private async Task EnsureYoutubePlayerAsync()
    {
        if (webViewEnvironment is null) return;
        if (youtubePlayerWebView is null)
        {
            youtubePlayerWebView = new WebView2
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            WebViewHost.Children.Add(youtubePlayerWebView);
            youtubeWatchPlayer = new YoutubeWatchPlayerService(youtubePlayerWebView, injectionService);
        }
        await youtubeWatchPlayer!.EnsureReadyAsync(webViewEnvironment);
        youtubeWatchPlayer.RememberVolume(playerService?.LastVolumeLevel ?? settingsService.Settings.YoutubeMusic.VolumeLevel, playerService?.LastMuted ?? settingsService.Settings.YoutubeMusic.IsMuted);
    }

    private async Task MaybeUnloadYoutubePlayerAsync()
    {
        if (youtubeWatchPlayer is null || youtubePlayerWebView is null) return;
        if (youtubePlayerActive && lastNowPlaying is not null && (!lastNowPlaying.IsPaused || isPlayerPageVisible))
        {
            youtubeIdleSinceUtc = DateTime.MinValue;
            return;
        }
        if (youtubePlayerActive) return;
        if (youtubeIdleSinceUtc == DateTime.MinValue) youtubeIdleSinceUtc = DateTime.UtcNow;
        var minutes = Math.Max(0, settingsService.Settings.YoutubeMusic.YoutubePlayerUnloadMinutes);
        if (minutes > 0 && (DateTime.UtcNow - youtubeIdleSinceUtc).TotalMinutes < minutes) return;
        await youtubeWatchPlayer.UnloadAsync();
        youtubeIdleSinceUtc = DateTime.MinValue;
    }

    private WebView2 ActiveVideoView() => youtubePlayerActive && youtubePlayerWebView is not null ? youtubePlayerWebView : YoutubeWebView;

    private WebView2 CatalogView => catalogWebView ?? YoutubeWebView;

    private async Task EnsureCatalogWebViewAsync()
    {
        if (webViewEnvironment is null || catalogWebView is not null) return;
        catalogWebView = new WebView2
        {
            Width = 1280,
            Height = 720,
            Opacity = 0,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(-4000, 0, 0, 0),
        };
        ContentHost.Children.Insert(0, catalogWebView);
        var core = await webViewSessionService.PrepareAsync(catalogWebView, webViewEnvironment, enableContextMenus: false, url => YoutubeUrlHelper.IsAllowedSessionUrl(url, false));
        await injectionService.InstallAsync(catalogWebView, false);
        try { core.IsMuted = true; } catch { }
        core.NavigationCompleted += (_, _) =>
        {
            if (hiddenSessionService is not null)
                hiddenSessionService.HasCompletedFirstNavigation = true;
        };
        var loaded = new TaskCompletionSource<bool>();
        void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args) => loaded.TrySetResult(args.IsSuccess);
        core.NavigationCompleted += OnCompleted;
        core.Navigate(settingsService.Settings.YoutubeMusic.Url);
        await Task.WhenAny(loaded.Task, Task.Delay(8000));
        core.NavigationCompleted -= OnCompleted;
        catalogNavService = new YoutubePlayerService(catalogWebView);
        if (hiddenSessionService is not null)
            hiddenSessionService.HasCompletedFirstNavigation = true;
        ChildWindowHelper.HideOffscreenWebViews(WindowInterop.GetHwnd(this));
    }

    private async Task EnsureBrowseWebViewAsync()
    {
        if (webViewEnvironment is null || youtubeBrowseWebView is not null) return;
        youtubeBrowseWebView = new WebView2
        {
            Width = 1280,
            Height = 720,
            Opacity = 0,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(-4000, 0, 0, 0),
        };
        ContentHost.Children.Insert(0, youtubeBrowseWebView);
        channelVideoService = new YoutubeChannelVideoService(youtubeBrowseWebView);
        await channelVideoService.EnsureReadyAsync(webViewEnvironment);
        ChildWindowHelper.HideOffscreenWebViews(WindowInterop.GetHwnd(this));
    }

    private async Task EnrichProfileVideosAsync(string url, string cacheKey, CatalogPage page)
    {
        var merged = await MergeProfileVideosAsync(url, page);
        if (!string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase)) return;
        pageCacheService.Set(cacheKey, merged);
        if (!isPlayerPageVisible && !isLoginVisible)
            await ShowCatalogPageAsync(merged, animate: false);
    }

    private async Task<CatalogPage> MergeProfileVideosAsync(string url, CatalogPage page)
    {
        await EnsureBrowseWebViewAsync();
        if (channelVideoService is null) return page;
        var channelId = YoutubeUrlHelper.ReadChannelId(url);
        if (string.IsNullOrWhiteSpace(channelId))
            channelId = YoutubeUrlHelper.ReadChannelId(page.Href);
        if (string.IsNullOrWhiteSpace(channelId)) return page;
        var videos = await channelVideoService.LoadVideosAsync(channelId);
        ChildWindowHelper.HideOffscreenWebViews(WindowInterop.GetHwnd(this));
        if (videos.Count == 0) return page;
        page.Shelves.RemoveAll(shelf => (shelf.Title ?? "").Contains("video", StringComparison.OrdinalIgnoreCase));
        page.Shelves.Insert(0, new HomeShelf { Title = "Videos", Cards = videos });
        return CatalogDedupe.Apply(page);
    }

    private async Task ShowSkeletonAsync()
    {
        PageStatusText.Visibility = Visibility.Collapsed;
        catalogPageUi.ShowSkeleton(NativePageContent, GetThemeBrush);
        await Task.Yield();
    }

    private void ShowRetry()
    {
        catalogPageUi.ShowRetry(NativePageContent, GetThemeBrush, OnRetryClicked);
    }

    private async void OnRetryClicked(object sender, RoutedEventArgs e)
    {
        pageCacheService.Invalidate(CacheKeyFor(currentSection, currentUrl));
        await OpenNativePageAsync(currentSection, currentUrl, pushHistory: false, forceRefresh: true);
    }

    private async Task ShowCatalogPageAsync(CatalogPage page, bool animate)
    {
        if (playlistLocallyReordered && currentPage is not null)
            ApplyLocalTrackOrder(page, currentPage.Tracks);
        var generation = pageLoadGeneration;
        currentPage = page;
        if (page.Kind == "home")
        {
            if (string.IsNullOrWhiteSpace(page.AvatarUrl)) page.AvatarUrl = accountAvatarUrl;
            if (string.IsNullOrWhiteSpace(page.AccountName)) page.AccountName = accountName;
            if (string.IsNullOrWhiteSpace(accountName) && !string.IsNullOrWhiteSpace(page.AccountName))
                accountName = page.AccountName.Trim();
            if (page.HomePlaylists.Count == 0)
                page.HomePlaylists = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                    card.MediaKind == "playlist"
                    || (card.Href ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)
                    || (card.Href ?? "").Contains("/browse/VL", StringComparison.OrdinalIgnoreCase)).Take(8).ToList();
        }
        ApplySavedTrackOrder(page);
        PageStatusText.Visibility = Visibility.Collapsed;
        if (page.Kind is not "detail" and not "album" and not "playlist")
            await WaitForFirstImagesAsync(page);
        if (animate)
            await MotionHelper.SlidePageOutAsync(PageHost);
        if (generation != pageLoadGeneration || !ReferenceEquals(currentPage, page))
        {
            MotionHelper.Reset(PageHost);
            return;
        }
        nativePageRenderer.RenderBrowse(
            NativePageContent,
            page,
            libraryTab,
            GetThemeBrush,
            card =>
            {
                var button = nativePageRenderer.ShelfRenderer.CreateCard(card, GetThemeBrush, OnNativeCardClicked, OnCardPointerEntered, OnCardPointerExited);
                if (button.Tag is HomeShelfRenderer.HomeCardVisual visual && visual.Author is not null)
                    visual.Author.Tapped += OnAuthorTapped;
                return button;
            },
            OnNativeTrackClicked,
            OnNativeShelfWheel,
            OnLibraryTabClicked,
            searchTab,
            OnSearchTabClicked,
            new NativePageActions
            {
                PlaylistSaveHandler = OnPlaylistSaveClicked,
                PlaylistLikeHandler = OnPlaylistLikeClicked,
                SubscribeHandler = OnProfileSubscribeClicked,
                ProfileTabHandler = OnProfileTabClicked,
                PlaylistDragBinder = EnablePlaylistDrag,
                ProfileTab = profileTab,
                HomeGreeting = page.Kind == "home" && !string.IsNullOrWhiteSpace(accountName)
                    ? (settingsService.Settings.Home.GreetingTemplate ?? "haii {user} (´꒳`)").Replace("{user}", accountName)
                    : (page.Kind == "home" && !string.IsNullOrWhiteSpace(page.AccountName)
                        ? (settingsService.Settings.Home.GreetingTemplate ?? "haii {user} (´꒳`)").Replace("{user}", page.AccountName)
                        : null),
                ShowHomePlaylists = settingsService.Settings.Home.ShowHomePlaylists,
            },
            animate);
        NativePageScrollViewer.ChangeView(null, 0, null, true);
        MotionHelper.Reset(PageHost);
        if (animate) MotionHelper.SlidePageIn(PageHost);
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
        ImageCache.Prefetch(nativePageRenderer.PrefetchImageUrls(page), DispatcherQueue);
        if (!ShouldShowWebViewSurface())
            SetWebViewHostMode(WebViewHostMode.Hidden);
    }

    private async Task WaitForFirstImagesAsync(CatalogPage page)
    {
        var urls = nativePageRenderer.FirstVisibleImageUrls(page).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        if (urls.Count == 0) return;
        var loads = urls.Select(url => ImageCache.GetAsync(url, DispatcherQueue)).ToArray();
        if (string.Equals(page.Kind, "search", StringComparison.OrdinalIgnoreCase)) return;
        await Task.WhenAny(Task.WhenAll(loads), Task.Delay(900));
    }

    private async void OnNativeCardClicked(object sender, RoutedEventArgs e)
    {
        if (trackReorderController.ConsumeIgnoredClick())
            return;
        if (sender is Button { Tag: HomeShelfRenderer.HomeCardVisual visual })
            await OpenCardAsync(visual.Card.Href, visual.Card.Title, visual.Card.Subtitle, visual.Card.ThumbnailUrl, visual.Card.MediaKind == "video");
    }

    private async void OnAuthorTapped(object sender, TappedRoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is TextBlock { Tag: string channelHref } && !string.IsNullOrWhiteSpace(channelHref))
            await OpenNativePageAsync("profile", channelHref, pushHistory: true);
    }

    private async void OnNativeTrackClicked(object sender, RoutedEventArgs e)
    {
        if (trackReorderController.ConsumeIgnoredClick())
            return;
        if (sender is Button { Tag: CatalogTrack track } button)
        {
            var fromQueue = IsInsideQueue(button);
            await OpenCardAsync(track.Href, track.Title, track.Subtitle, track.ThumbnailUrl, isVideo: null, fromQueue: fromQueue, fromPlaylist: !fromQueue && IsPlaylistPageTrack(track));
        }
        else if (sender is Button { Tag: HomeShelfRenderer.HomeCardVisual visual })
            await OpenCardAsync(visual.Card.Href, visual.Card.Title, visual.Card.Subtitle, visual.Card.ThumbnailUrl, visual.Card.MediaKind == "video");
    }

    private async Task OpenCardAsync(string href, string? title = null, string? channel = null, string? thumbnailUrl = null, bool? isVideo = null, bool fromQueue = false, bool fromPlaylist = false)
    {
        if (string.IsNullOrWhiteSpace(href)) return;
        href = YoutubeUrlHelper.CanonicalizeHref(href);
        if (YoutubeUrlHelper.IsWatchUrl(href) || href.Contains("v=", StringComparison.OrdinalIgnoreCase))
        {
            ApplyOptimisticNowPlaying(href, title, channel, thumbnailUrl, isVideo);
            var playTask = PlayHrefAsyncRouted(href, fromQueue, fromPlaylist);
            if (!isPlayerPageVisible)
                await ShowPlayerPageAsync(playTask);
            else
                await playTask;
            return;
        }
        await OpenNativePageAsync(YoutubeUrlHelper.SectionForUrl(href), href, pushHistory: true);
    }

    private async Task PlayHrefAsyncRouted(string href, bool fromQueue = false, bool fromPlaylist = false)
    {
        await PlayHrefAsync(href, fromQueue, fromPlaylist);
    }

    private void ApplyOptimisticNowPlaying(string href, string? title, string? channel, string? thumbnailUrl, bool? isVideo)
    {
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        var previousId = lastNowPlaying?.VideoId;
        var next = lastNowPlaying ?? new NowPlaying();
        next.VideoId = string.IsNullOrWhiteSpace(videoId) ? next.VideoId : videoId;
        if (!string.IsNullOrWhiteSpace(title)) next.Title = title;
        if (!string.IsNullOrWhiteSpace(channel)) next.Channel = channel;
        if (!string.IsNullOrWhiteSpace(thumbnailUrl)) next.ThumbnailUrl = thumbnailUrl;
        else if (!string.IsNullOrWhiteSpace(videoId)) next.ThumbnailUrl = "https://i.ytimg.com/vi/" + videoId + "/hqdefault.jpg";
        if (isVideo is bool videoFlag) next.IsVideo = videoFlag;
        else if (!string.Equals(videoId, previousId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(previousId))
            next.IsVideo = YoutubeUrlHelper.IsRegularYoutubeUrl(href) || (isPlayerPageVisible && ToggleShowsVideo() && lastNowPlaying?.IsVideo == true);
        next.WatchUrl = href;
        next.IsPaused = false;
        lastNowPlaying = next;
        optimisticVideoId = next.VideoId ?? "";
        optimisticUntilUtc = DateTime.UtcNow.AddSeconds(6);
        UpdatePlayerUi(next);
        _ = UpdateDiscordPresenceIfChangedAsync(next);
    }

    private async Task PlayYoutubeHrefAsync(string href, bool fromQueue = false, bool fromPlaylist = false)
    {
        if (playerService is null) return;
        await EnsureYoutubePlayerAsync();
        if (youtubeWatchPlayer is null) return;
        youtubePlayerActive = true;
        youtubeIdleSinceUtc = DateTime.MinValue;
        BeginQueueForPlay(YoutubeUrlHelper.ReadVideoId(href), fromQueue, fromPlaylist);
        await playerService.PlayPauseAsync();
        var musicNow = await playerService.ReadNowPlayingAsync();
        if (musicNow is { IsPaused: false })
            await playerService.PlayPauseAsync();
        await youtubeWatchPlayer.PlayAsync(href);
        await youtubeWatchPlayer.SetVolumeAsync(playerService.LastVolumeLevel);
        await youtubeWatchPlayer.SetMutedAsync(playerService.LastMuted);
        youtubeWatchPlayer.MarkActive();
        if (lastNowPlaying is not null) lastNowPlaying.IsVideo = true;
        if (isPlayerPageVisible && !fromQueue)
        {
            if (playlistQueueOwned)
                RenderQueue(lastQueueTracks.ToList());
            else
            {
                RenderCurrentTrackQueue();
                _ = RefreshQueueAsync();
            }
        }
    }

    private async Task PlayHrefAsync(string href, bool fromQueue = false, bool fromPlaylist = false, double startSeconds = 0)
    {
        if (hiddenSessionService is null || playerService is null) return;
        songToResume = null;
        if (youtubeWatchPlayer is not null)
        {
            await youtubeWatchPlayer.PauseAsync();
            youtubePlayerActive = false;
            youtubeIdleSinceUtc = DateTime.UtcNow;
        }
        href = AttachPlaylistContext(href, fromQueue, fromPlaylist);
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
        var token = hiddenSessionService.BeginPlay();
        BeginQueueForPlay(videoId, fromQueue, fromPlaylist);
        await hiddenSessionService.PlayHrefAsync(href, token, startSeconds);
        // A newer song was picked while this one was starting.
        if (!hiddenSessionService.IsPlayCurrent(token)) return;
        await playerService.TurnOffYoutubeRepeatAsync();
        await playerService.EnsurePlaybackAsync();
        await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
        await playerService.SetMutedAsync(playerService.LastMuted);
        await RefreshTrackVideoFlagAsync();
        if (!isPlayerPageVisible && !isPlayerRevealAnimating) return;
        if (!playlistQueueOwned && lastQueueTracks.Count <= 1)
            RenderCurrentTrackQueue();
        _ = RefreshQueueAsync();
    }

    private void BeginQueueForPlay(string videoId, bool fromQueue, bool fromPlaylist = false)
    {
        if (fromQueue && QueueIndexOf(videoId) >= 0)
        {
            lastQueueVideoId = videoId;
            HighlightQueue();
            MaybeAutoscrollQueue(force: true);
            return;
        }
        lastQueueSignature = "";
        lastQueueVideoId = "";
        queueRefreshAttempts = 0;
        queueLocallyReordered = false;
        lastQueueTracks.Clear();
        if (fromPlaylist && SeedPlaylistQueue(videoId)) return;
        playlistQueueOwned = false;
        activePlaylistId = "";
        activePlaylistKey = "";
    }

    private int QueueIndexOf(string? videoId) => string.IsNullOrWhiteSpace(videoId)
        ? -1
        : lastQueueTracks.FindIndex(track => YoutubeUrlHelper.ReadVideoId(track.Href) == videoId);

    // The player holds one song at a time, so the app decides what follows it.
    private async Task<bool> ContinueAfterSongEndAsync(NowPlaying nowPlaying)
    {
        if (!nowPlaying.HasEnded) handledEndVideoId = "";
        if (lastNowPlaying is not { } previous || playerService is null) return false;
        if (string.IsNullOrWhiteSpace(nowPlaying.VideoId) || DateTime.UtcNow < optimisticUntilUtc) return false;

        var stoppedAtEnd = nowPlaying.HasEnded && nowPlaying.VideoId == previous.VideoId && handledEndVideoId != nowPlaying.VideoId;
        if (!stoppedAtEnd && !YoutubeLeftQueue(previous, nowPlaying)) return false;
        handledEndVideoId = nowPlaying.VideoId;

        var settings = settingsService.Settings.YoutubeMusic;
        if (settings.RepeatMode == RepeatMode.One)
        {
            if (stoppedAtEnd) await playerService.RestartAsync();
            else await PlayQueueTrackAsync(lastQueueTracks[QueueIndexOf(previous.VideoId)]);
            return true;
        }
        var mayContinue = playlistQueueOwned || settings.IsAutoplayEnabled || settings.RepeatMode == RepeatMode.All;
        return mayContinue && await PlayNextTrackAsync();
    }

    // YouTube can still move on by itself. True when a finished song was followed by one we did not show as next.
    private bool YoutubeLeftQueue(NowPlaying previous, NowPlaying nowPlaying)
    {
        if (nowPlaying.HasEnded || nowPlaying.VideoId == previous.VideoId) return false;
        var hadFinished = previous.DurationSeconds > 0
            && previous.DurationSeconds - previous.PositionSeconds <= QueueAdvanceWindowSeconds;
        var previousIndex = QueueIndexOf(previous.VideoId);
        if (!hadFinished || previousIndex < 0) return false;
        return settingsService.Settings.YoutubeMusic.RepeatMode == RepeatMode.One
            || QueueIndexOf(nowPlaying.VideoId) != previousIndex + 1;
    }

    private bool SeedPlaylistQueue(string videoId)
    {
        if (currentPage is null || currentPage.Tracks.Count == 0) return false;
        if (!(HomeShelfRenderer.IsPlaylistPage(currentPage) || HomeShelfRenderer.IsAlbumPage(currentPage))) return false;
        if (!string.IsNullOrWhiteSpace(videoId)
            && !currentPage.Tracks.Any(track => (track.Href ?? "").Contains(videoId, StringComparison.OrdinalIgnoreCase)))
            return false;
        activePlaylistId = ResolveCurrentPlaylistId();
        activePlaylistKey = CacheKeyFor(currentSection == "player" ? playerReturnSection : currentSection, currentPage.Href ?? currentUrl);
        playlistQueueOwned = true;
        lastQueueTracks.AddRange(currentPage.Tracks.Select(track => WithActivePlaylistId(track)));
        lastQueueSignature = string.Join("|", lastQueueTracks.Select(track => track.Href + track.Title));
        lastQueueVideoId = videoId;
        lastQueueCount = lastQueueTracks.Count;
        return lastQueueTracks.Count > 0;
    }

    private bool IsPlaylistPageTrack(CatalogTrack track)
    {
        if (currentPage is null) return false;
        if (!(HomeShelfRenderer.IsPlaylistPage(currentPage) || HomeShelfRenderer.IsAlbumPage(currentPage))) return false;
        return currentPage.Tracks.Any(pageTrack => IndexOfTrack([pageTrack], track) >= 0
            || string.Equals(pageTrack.Href, track.Href, StringComparison.OrdinalIgnoreCase));
    }

    private string ResolveCurrentPlaylistId()
    {
        var fromPage = YoutubeUrlHelper.ReadPlaylistId(currentPage?.Href);
        if (!string.IsNullOrWhiteSpace(fromPage)) return fromPage;
        var fromUrl = YoutubeUrlHelper.ReadPlaylistId(currentUrl);
        if (!string.IsNullOrWhiteSpace(fromUrl)) return fromUrl;
        return YoutubeUrlHelper.ReadPlaylistId(playerReturnUrl);
    }

    private string AttachPlaylistContext(string href, bool fromQueue, bool fromPlaylist)
    {
        var playlistId = YoutubeUrlHelper.ReadPlaylistId(href);
        if (string.IsNullOrWhiteSpace(playlistId) && fromPlaylist)
            playlistId = ResolveCurrentPlaylistId();
        if (string.IsNullOrWhiteSpace(playlistId) && (fromQueue || playlistQueueOwned))
            playlistId = string.IsNullOrWhiteSpace(activePlaylistId) ? ResolveCurrentPlaylistId() : activePlaylistId;
        return YoutubeUrlHelper.WithPlaylistId(href, playlistId);
    }

    private CatalogTrack WithActivePlaylistId(CatalogTrack track) => new()
    {
        Title = track.Title,
        Subtitle = track.Subtitle,
        ThumbnailUrl = track.ThumbnailUrl,
        Href = YoutubeUrlHelper.WithPlaylistId(track.Href, activePlaylistId),
        ChannelHref = track.ChannelHref,
        Duration = track.Duration
    };

    private bool IsActivePlaylistPage()
    {
        if (!playlistQueueOwned || currentPage is null) return false;
        var section = currentSection == "player" ? playerReturnSection : currentSection;
        var key = CacheKeyFor(section, currentPage.Href ?? currentUrl);
        if (string.Equals(key, activePlaylistKey, StringComparison.OrdinalIgnoreCase)) return true;
        var pageId = YoutubeUrlHelper.ReadPlaylistId(currentPage.Href);
        if (string.IsNullOrWhiteSpace(pageId))
            pageId = YoutubeUrlHelper.ReadPlaylistId(currentUrl);
        return !string.IsNullOrWhiteSpace(activePlaylistId)
            && string.Equals(pageId, activePlaylistId, StringComparison.OrdinalIgnoreCase);
    }

    private bool IsInsideQueue(DependencyObject? node)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, QueueHost)) return true;
            node = VisualTreeHelper.GetParent(node);
        }
        return false;
    }

    private async Task ShowPlayerPageAsync(Task? playTask = null)
    {
        if (isPlayerRevealAnimating) return;
        if (!isPlayerPageVisible)
        {
            playerReturnSection = currentSection == "player" ? playerReturnSection : currentSection;
            playerReturnUrl = currentUrl;
        }
        if (pushHistoryNeeded())
            history.Push(new NativeRoute { Section = currentSection, Url = currentUrl });
        currentSection = "player";
        isLoginVisible = false;
        LoginChrome.Visibility = Visibility.Collapsed;
        SettingsOverlay.Visibility = Visibility.Collapsed;
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        await RunPlayerRevealAsync("player open", () => SwitchToPlayerPageAsync(playTask));
        ShowPlayerVideoIfReady();
        _ = SyncVideoSurfaceLayoutSoonAsync();
    }

    // Always reveals the page again and clears the flag, so one failed request cannot lock the player.
    private async Task RunPlayerRevealAsync(string context, Func<Task> switchPage)
    {
        isPlayerRevealAnimating = true;
        playerRevealVideoShown = false;
        try
        {
            await switchPage();
        }
        catch (Exception exception)
        {
            ErrorLog.Write(context, exception);
        }
        try
        {
            await MotionHelper.RevealCircleAsync(PageHost, expand: true);
        }
        finally
        {
            isPlayerRevealAnimating = false;
        }
    }

    private async Task SwitchToPlayerPageAsync(Task? playTask)
    {
        var collapseTask = MotionHelper.RevealCircleAsync(PageHost, expand: false);
        var prepareTask = PreparePlayerOpenAsync(playTask);
        await collapseTask;
        isPlayerPageVisible = true;
        NativePageScrollViewer.Visibility = Visibility.Collapsed;
        PlayerPageHost.Opacity = 1;
        PlayerPageHost.IsHitTestVisible = true;
        PlayerPageHost.Visibility = Visibility.Visible;
        MotionHelper.Reset(PageHost);
        RenderPlayerQueue();
        LayoutPlayerVideoFrame();
        PlayerCoverHost.Visibility = Visibility.Visible;
        VideoFrame.Opacity = 0;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        _ = RefreshQueueAsync();
        if (lastNowPlaying is not null)
        {
            var dispatcher = new CoverArtController.DispatcherQueueSafe(DispatcherQueue);
            _ = playerCoverController.SetAsync(PlayerPageArtFront, PlayerPageArtBack, ResolveNowPlayingThumbnail(lastNowPlaying), dispatcher);
        }
        await prepareTask;
        var wantVideo = ToggleShowsVideo() && lastNowPlaying?.IsVideo == true;
        if (wantVideo && isVideoSurfaceReady)
            lastAppliedVideoSurface = true;
        else
            ApplyPlayerSurfaceMode();
        PlayerPageHost.UpdateLayout();
        PlayerStage.UpdateLayout();
        LayoutPlayerVideoFrame();
    }

    private async Task PreparePlayerOpenAsync(Task? playTask)
    {
        if (playTask is not null)
            await playTask;
        await DetectTrackVideoAsync();
        if (ToggleShowsVideo() && lastNowPlaying?.IsVideo == true)
            await PrepareVideoBeforeOpenAsync();
    }

    private void RenderPlayerQueue()
    {
        if (lastQueueTracks.Count > 1)
            RenderQueue(lastQueueTracks.ToList());
        else
            RenderCurrentTrackQueue();
        MaybeAutoscrollQueue(force: true);
    }

    private static bool CatalogPageContentMatches(CatalogPage? left, CatalogPage? right)
    {
        if (left is null || right is null) return false;
        if (!string.Equals(left.Title, right.Title, StringComparison.Ordinal)
            || left.Tracks.Count != right.Tracks.Count
            || left.Shelves.Count != right.Shelves.Count)
            return false;
        for (var index = 0; index < left.Tracks.Count; index++)
        {
            if (!string.Equals(left.Tracks[index].Href, right.Tracks[index].Href, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(left.Tracks[index].Title, right.Tracks[index].Title, StringComparison.Ordinal))
                return false;
        }
        for (var shelfIndex = 0; shelfIndex < left.Shelves.Count; shelfIndex++)
        {
            var leftCards = left.Shelves[shelfIndex].Cards;
            var rightCards = right.Shelves[shelfIndex].Cards;
            if (leftCards.Count != rightCards.Count) return false;
            for (var cardIndex = 0; cardIndex < leftCards.Count; cardIndex++)
            {
                if (!string.Equals(leftCards[cardIndex].Href, rightCards[cardIndex].Href, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(leftCards[cardIndex].Title, rightCards[cardIndex].Title, StringComparison.Ordinal))
                    return false;
            }
        }
        return true;
    }

    private async Task DetectTrackVideoAsync()
    {
        if (youtubePlayerActive)
        {
            if (lastNowPlaying is not null) lastNowPlaying.IsVideo = true;
            return;
        }
        await RefreshTrackVideoFlagAsync();
        if (!ToggleShowsVideo() || lastNowPlaying?.IsVideo == true) return;
        var attempts = lastNowPlaying?.IsVideo == false ? 2 : 6;
        for (var attempt = 0; attempt < attempts && lastNowPlaying?.IsVideo != true; attempt++)
        {
            await Task.Delay(80);
            await RefreshTrackVideoFlagAsync();
        }
    }

    private async Task RefreshTrackVideoFlagAsync()
    {
        if (playerService is null || lastNowPlaying is null) return;
        var nowPlaying = await ReadNowPlayingAsync();
        if (nowPlaying is null) return;
        if (!string.IsNullOrWhiteSpace(nowPlaying.VideoId)
            && !string.IsNullOrWhiteSpace(lastNowPlaying.VideoId)
            && !string.Equals(nowPlaying.VideoId, lastNowPlaying.VideoId, StringComparison.OrdinalIgnoreCase))
            return;
        lastNowPlaying.IsVideo = youtubePlayerActive || nowPlaying.IsVideo;
    }

    private async Task PrepareVideoBeforeOpenAsync()
    {
        isPreparingPlayerOpen = true;
        try
        {
            PlayerPageHost.Opacity = 0;
            PlayerPageHost.IsHitTestVisible = false;
            PlayerPageHost.Visibility = Visibility.Visible;
            PlayerPageHost.UpdateLayout();
            PlayerStage.UpdateLayout();
            LayoutPlayerVideoFrame();
            var generation = ++playerSurfaceGeneration;
            var prepare = PreparePlayerSurfaceAsync(true, generation);
            var finished = await Task.WhenAny(prepare, Task.Delay(1800));
            if (finished != prepare)
            {
                playerSurfaceGeneration++;
                isVideoSurfaceReady = false;
                SetWebViewHostMode(WebViewHostMode.Hidden);
            }
            else
                await prepare;
        }
        finally
        {
            isPreparingPlayerOpen = false;
            if (!isPlayerPageVisible && !isPlayerRevealAnimating)
            {
                PlayerPageHost.Visibility = Visibility.Collapsed;
                PlayerPageHost.Opacity = 1;
                PlayerPageHost.IsHitTestVisible = true;
            }
        }
    }

    private bool pushHistoryNeeded() => !isPlayerPageVisible;

    private void RenderCurrentTrackQueue()
    {
        if (lastNowPlaying is not null)
            RenderQueue([TrackFor(lastNowPlaying)]);
    }

    private static CatalogTrack TrackFor(NowPlaying nowPlaying) => new()
    {
        Title = nowPlaying.Title ?? "",
        Subtitle = nowPlaying.Channel ?? "",
        ThumbnailUrl = ResolveNowPlayingThumbnail(nowPlaying),
        Href = string.IsNullOrWhiteSpace(nowPlaying.VideoId) ? "" : "https://music.youtube.com/watch?v=" + nowPlaying.VideoId,
    };

    private void RenderQueue(IReadOnlyList<CatalogTrack> tracks, bool force = false)
    {
        var signature = string.Join("|", tracks.Select(track => track.Href + track.Title));
        if (!force && signature == lastQueueSignature && QueueCubesMatch(tracks))
        {
            HighlightQueue();
            return;
        }
        lastQueueSignature = signature;
        lastQueueCount = tracks.Count;
        lastQueueTracks.Clear();
        lastQueueTracks.AddRange(tracks);
        QueueHost.Children.Clear();
        var currentIndex = QueueIndexOf(lastNowPlaying?.VideoId);
        var grid = new StackPanel { Spacing = 8 };
        for (var index = 0; index < tracks.Count; index += 2)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            foreach (var track in tracks.Skip(index).Take(2))
            {
                var cube = nativePageRenderer.ShelfRenderer.CreateQueueCube(track, GetThemeBrush, OnNativeTrackClicked);
                var trackIndex = lastQueueTracks.IndexOf(track);
                StyleQueueCube(cube, trackIndex == currentIndex, trackIndex == currentIndex + 1);
                EnableQueueDrag(cube, track);
                row.Children.Add(cube);
                MotionHelper.DropIn(cube, 20 + index * 16);
            }
            grid.Children.Add(row);
        }
        QueueHost.Children.Add(grid);
        HighlightQueue();
        MaybeAutoscrollQueue(force: true);
    }

    private void StyleQueueCube(Button cube, bool isCurrent, bool isNext)
    {
        if (cube.Content is not Border frame) return;
        frame.BorderThickness = new Thickness(isCurrent ? 2 : isNext ? 1 : 0);
        frame.BorderBrush = isCurrent
            ? GetThemeBrush("LeafAccentBrush")
            : isNext
                ? GetThemeBrush("LeafBorderBrush")
                : new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        if (frame.Child is Grid cover)
        {
            var existing = cover.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == "QueueWaveHost");
            if (existing is not null) cover.Children.Remove(existing);
        }
    }

    private void EnableQueueDrag(Button cube, CatalogTrack track)
    {
        cube.Tag = track;
    }

    private void HighlightQueue()
    {
        if (QueueHost.Children.Count == 0) return;
        var currentIndex = QueueIndexOf(lastNowPlaying?.VideoId);
        var index = 0;
        foreach (var row in QueueHost.Children.OfType<StackPanel>().SelectMany(panel => panel.Children.OfType<StackPanel>()))
        {
            foreach (var cube in row.Children.OfType<Button>())
            {
                StyleQueueCube(cube, index == currentIndex, index == currentIndex + 1);
                index++;
            }
        }
    }

    private void MaybeAutoscrollQueue(bool force = false)
    {
        if (!settingsService.Settings.YoutubeMusic.IsQueueAutoscrollEnabled) return;
        if (QueueHost.Children.Count == 0) return;
        var currentId = lastNowPlaying?.VideoId ?? "";
        var resumeSeconds = Math.Max(0, settingsService.Settings.YoutubeMusic.QueueAutoscrollResumeSeconds);
        var userRecentlyScrolled = lastUserQueueScrollUtc != DateTime.MinValue
            && (DateTime.UtcNow - lastUserQueueScrollUtc).TotalSeconds < resumeSeconds;
        if (userRecentlyScrolled) return;
        var userScrolledSinceAutoscroll = lastUserQueueScrollUtc > lastAutoscrollUtc;
        if (!force && !userScrolledSinceAutoscroll && string.Equals(lastAutoscrollVideoId, currentId, StringComparison.OrdinalIgnoreCase))
            return;

        var currentIndex = QueueIndexOf(currentId);
        Button? currentCube = null;
        var index = 0;
        foreach (var row in QueueHost.Children.OfType<StackPanel>().SelectMany(panel => panel.Children.OfType<StackPanel>()))
        {
            foreach (var cube in row.Children.OfType<Button>())
            {
                if (index == currentIndex) currentCube = cube;
                index++;
            }
        }
        if (currentCube is null) return;
        try
        {
            var transform = currentCube.TransformToVisual(QueueScrollViewer);
            var point = transform.TransformPoint(new Point(0, 0));
            var target = Math.Max(0, QueueScrollViewer.VerticalOffset + point.Y - 12);
            isQueueAutoScrolling = true;
            QueueScrollViewer.ChangeView(null, target, null, false);
            lastAutoscrollVideoId = currentId;
            lastAutoscrollUtc = DateTime.UtcNow;
        }
        catch
        {
        }
        finally
        {
            isQueueAutoScrolling = false;
        }
    }

    private void OnQueueScrollViewerViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (isQueueAutoScrolling || e.IsIntermediate) return;
        lastUserQueueScrollUtc = DateTime.UtcNow;
    }

    private void OnQueueScrollViewerPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        lastUserQueueScrollUtc = DateTime.UtcNow;
    }

    private async Task RefreshQueueAsync(bool force = false)
    {
        if (!force && !isPlayerPageVisible && !isPlayerRevealAnimating) return;
        var videoId = lastNowPlaying?.VideoId ?? "";
        lastQueueVideoId = videoId;
        if (playlistQueueOwned || (!force && QueueContinuesAfter(videoId)))
        {
            RenderPlayerQueue();
            return;
        }
        if (string.IsNullOrWhiteSpace(videoId) || queueLoadingVideoId == videoId) return;

        queueLoadingVideoId = videoId;
        try
        {
            var tracks = await queueUi.LoadAsync(videoId);
            UpdateInnerTubeDump();
            if (tracks.Count == 0 || playlistQueueOwned || lastNowPlaying?.VideoId != videoId) return;
            if (!tracks.Any(track => YoutubeUrlHelper.ReadVideoId(track.Href) == videoId))
                tracks.Insert(0, TrackFor(lastNowPlaying));
            FillQueueTitles(tracks);
            queueLocallyReordered = false;
            RenderQueue(tracks);
            await SyncAutoplayAsync();
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("queue", exception);
        }
        finally
        {
            if (queueLoadingVideoId == videoId) queueLoadingVideoId = "";
        }
    }

    private bool QueueContinuesAfter(string videoId)
    {
        var index = QueueIndexOf(videoId);
        var isLast = index == lastQueueTracks.Count - 1;
        var wraps = settingsService.Settings.YoutubeMusic.RepeatMode == RepeatMode.All && lastQueueTracks.Count > 1;
        return index >= 0 && (!isLast || wraps);
    }

    private static bool IsLoadFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or JsonException;

    private void FillQueueTitles(List<CatalogTrack> tracks)
    {
        var currentId = lastNowPlaying?.VideoId ?? "";
        foreach (var track in tracks)
        {
            if (CatalogTitleHelper.HasRealTitle(track.Title)) continue;
            var videoId = YoutubeUrlHelper.ReadVideoId(track.Href);
            if (!string.IsNullOrWhiteSpace(currentId)
                && string.Equals(videoId, currentId, StringComparison.OrdinalIgnoreCase)
                && CatalogTitleHelper.HasRealTitle(lastNowPlaying?.Title))
            {
                track.Title = lastNowPlaying!.Title ?? "";
                if (string.IsNullOrWhiteSpace(track.Subtitle))
                    track.Subtitle = lastNowPlaying.Channel ?? "";
            }
        }
    }

    private bool QueueCubesMatch(IReadOnlyList<CatalogTrack> tracks)
    {
        if (QueueHost.Children.Count == 0) return tracks.Count == 0;
        var cubes = QueueHost.Children.OfType<StackPanel>()
            .SelectMany(panel => panel.Children.OfType<StackPanel>())
            .SelectMany(row => row.Children.OfType<Button>())
            .ToList();
        if (cubes.Count != tracks.Count) return false;
        for (var index = 0; index < tracks.Count; index++)
        {
            if (cubes[index].Tag is not CatalogTrack cubeTrack) return false;
            if (!string.Equals(cubeTrack.Href, tracks[index].Href, StringComparison.OrdinalIgnoreCase)
                && IndexOfTrack([cubeTrack], tracks[index]) < 0)
                return false;
        }
        return true;
    }

    private void ApplyPlayerSurfaceMode()
    {
        var video = IsVideoSurfaceActive();
        lastAppliedVideoSurface = video;
        var showVideo = video && isVideoSurfaceReady && isPlayerPageVisible && !isPlayerRevealAnimating;
        var keepVideoVisible = isSwappingPlayerVideo && lastAppliedVideoSurface == true && isPlayerPageVisible;
        PlayerCoverHost.Visibility = showVideo || keepVideoVisible ? Visibility.Collapsed : Visibility.Visible;
        VideoFrame.Visibility = showVideo || keepVideoVisible || (video && (isPlayerRevealAnimating || isPreparingPlayerOpen)) ? Visibility.Visible : Visibility.Collapsed;
        if (video && !showVideo && !keepVideoVisible)
            VideoFrame.Opacity = 0;
        else if (keepVideoVisible)
            VideoFrame.Opacity = 1;
        UpdatePlayerModeToggle(animate: false);
        injectionService.IsVideoSurfaceEnabled = video;
        injectionService.IsVideoModeWanted = settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        var generation = ++playerSurfaceGeneration;
        _ = PreparePlayerSurfaceAsync(video, generation);
    }

    private async Task PreparePlayerSurfaceAsync(bool video, int generation)
    {
        isPreparingPlayerSurface = true;
        try
        {
            if ((!video || !isVideoSurfaceReady) && !isSwappingPlayerVideo)
            {
                isVideoSurfaceReady = false;
                SetWebViewHostMode(WebViewHostMode.Hidden);
            }
            if (!video)
            {
                await ActiveVideoView().ExecuteScriptAsync("typeof window.__leafClearVideoSurface === 'function' && window.__leafClearVideoSurface()");
            }
            await injectionService.SetVideoModeAsync(YoutubeWebView, settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture);
            if (!video || !isVideoSurfaceReady)
                await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
            if (generation != playerSurfaceGeneration) return;
            if (video)
            {
                if (!isVideoSurfaceReady)
                    SetWebViewHostMode(WebViewHostMode.Hidden);
                VideoFrame.Visibility = Visibility.Visible;
                VideoFrame.Opacity = isPlayerPageVisible && isVideoSurfaceReady ? 1 : 0;
                LayoutPlayerVideoFrame();
                for (var sizeAttempt = 0; sizeAttempt < 8 && IsVideoSurfaceActive() && generation == playerSurfaceGeneration; sizeAttempt++)
                {
                    await videoSurfaceController.RefreshSizeAsync(ActiveVideoView());
                    if (videoSurfaceController.VideoWidth > 0 && videoSurfaceController.VideoHeight > 0)
                        break;
                    await Task.Delay(50);
                }
                LayoutPlayerVideoFrame();
                VideoFrame.UpdateLayout();
                await injectionService.SetVideoModeAsync(YoutubeWebView, true);
                if (!youtubePlayerActive)
                    await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
                else if (youtubePlayerWebView is not null)
                {
                    await injectionService.ApplyPlaybackHelpersAsync(youtubePlayerWebView);
                    await youtubePlayerWebView.ExecuteScriptAsync(injectionService.ReadInjection("video-surface.js"));
                }
                var pinned = false;
                for (var attempt = 0; attempt < 10 && IsVideoSurfaceActive() && generation == playerSurfaceGeneration; attempt++)
                {
                    await videoSurfaceController.RefreshSizeAsync(ActiveVideoView());
                    LayoutPlayerVideoFrame();
                    var raw = await ActiveVideoView().ExecuteScriptAsync("typeof window.__leafPinVideoSurface === 'function' ? window.__leafPinVideoSurface() : false");
                    if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) && videoSurfaceController.VideoWidth > 0 && videoSurfaceController.VideoHeight > 0)
                    {
                        pinned = true;
                        break;
                    }
                    await Task.Delay(80);
                }
                if (generation != playerSurfaceGeneration) return;
                if (IsVideoSurfaceActive() && pinned)
                {
                    LayoutPlayerVideoFrame();
                    VideoFrame.UpdateLayout();
                    var firstWidth = VideoFrame.Width;
                    var firstHeight = VideoFrame.Height;
                    LayoutPlayerVideoFrame();
                    VideoFrame.UpdateLayout();
                    if (Math.Abs(VideoFrame.Width - firstWidth) > 1 || Math.Abs(VideoFrame.Height - firstHeight) > 1)
                    {
                        await Task.Delay(32);
                        LayoutPlayerVideoFrame();
                        VideoFrame.UpdateLayout();
                    }
                    isVideoSurfaceReady = VideoFrame.Width >= 32 && VideoFrame.Height >= 32;
                    ApplyVideoThemeCorners();
                    if (isVideoSurfaceReady && isPlayerPageVisible && !isPlayerRevealAnimating)
                        ShowPlayerVideoIfReady();
                }
                else
                {
                    isVideoSurfaceReady = false;
                    PlayerCoverHost.Visibility = Visibility.Visible;
                    VideoFrame.Visibility = Visibility.Collapsed;
                    SetWebViewHostMode(WebViewHostMode.Hidden);
                }
                return;
            }

            if (playerService is not null)
                await playerService.ClosePlayerPageAsync();
            if (generation != playerSurfaceGeneration) return;
            PlayerCoverHost.Visibility = Visibility.Visible;
            VideoFrame.Visibility = Visibility.Collapsed;
            SetWebViewHostMode(WebViewHostMode.Hidden);
        }
        finally
        {
            if (generation == playerSurfaceGeneration)
                isPreparingPlayerSurface = false;
        }
    }

    private bool IsVideoSurfaceActive() =>
        (isPlayerPageVisible || isPreparingPlayerOpen)
        && settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture
        && lastNowPlaying?.IsVideo == true;

    private bool ShouldShowWebViewSurface() => isLoginVisible || (isPlayerPageVisible && !isPlayerRevealAnimating && !isThemeRevealAnimating && ((IsVideoSurfaceActive() && isVideoSurfaceReady) || isSwappingPlayerVideo));

    private void LayoutPlayerVideoFrame()
    {
        PlayerPageHost.UpdateLayout();
        PlayerStage.UpdateLayout();
        if (!IsVideoSurfaceActive()) return;
        var fallbackWidth = Math.Max(0, PageHost.ActualWidth - 268 - 42);
        var fallbackHeight = Math.Max(0, PageHost.ActualHeight - 80);
        videoSurfaceController.LayoutFrame(PlayerStage, VideoFrame, fallbackWidth, fallbackHeight);
        VideoFrame.Visibility = Visibility.Visible;
        VideoFrame.Opacity = playerRevealVideoShown && isPlayerPageVisible ? 1 : 0;
        VideoFrame.UpdateLayout();
        ApplyVideoThemeCorners();
    }

    private async Task SwapPlayerVideoAsync()
    {
        if (!isPlayerPageVisible || isSwappingPlayerVideo) return;
        isSwappingPlayerVideo = true;
        try
        {
            PlayerCoverHost.Visibility = Visibility.Collapsed;
            VideoFrame.Visibility = Visibility.Visible;
            VideoFrame.Opacity = 1;
            SetWebViewHostMode(WebViewHostMode.Video);
            await DetectTrackVideoAsync();
            if (!ToggleShowsVideo() || lastNowPlaying?.IsVideo != true)
            {
                VideoFrame.Opacity = 0;
                PlayerCoverHost.Visibility = Visibility.Visible;
                if (PlayerPageArtFront is not null)
                    MotionHelper.CoverDropIn(PlayerPageArtFront);
                ApplyPlayerSurfaceMode();
                return;
            }
            lastAppliedVideoSurface = true;
            isVideoSurfaceReady = false;
            ApplyPlayerSurfaceMode();
            for (var attempt = 0; attempt < 16 && isPlayerPageVisible && IsVideoSurfaceActive(); attempt++)
            {
                if (isVideoSurfaceReady)
                {
                    ShowPlayerVideoIfReady();
                    return;
                }
                await Task.Delay(80);
            }
            ShowPlayerVideoIfReady();
        }
        finally
        {
            isSwappingPlayerVideo = false;
        }
    }

    private void ShowPlayerVideoIfReady()
    {
        if (!isPlayerPageVisible || isPlayerRevealAnimating || !IsVideoSurfaceActive() || !isVideoSurfaceReady) return;
        playerRevealVideoShown = true;
        LayoutPlayerVideoFrame();
        PlayerCoverHost.Visibility = Visibility.Collapsed;
        VideoFrame.Visibility = Visibility.Visible;
        VideoFrame.Opacity = 1;
        VideoFrame.UpdateLayout();
        ApplyVideoThemeCorners();
        SetWebViewHostMode(WebViewHostMode.Video);
        if (!SyncVideoSurfaceLayout())
            _ = SyncVideoSurfaceLayoutSoonAsync();
        else
            ShowVideoWindows();
    }

    private async Task<bool> PlayAdjacentNativeAsync(int delta)
    {
        if (lastQueueTracks.Count <= 1) return false;
        var currentIndex = QueueIndexOf(lastNowPlaying?.VideoId);
        if (currentIndex < 0) return false;
        var nextIndex = currentIndex + delta;
        if (settingsService.Settings.YoutubeMusic.RepeatMode == RepeatMode.All)
            nextIndex = (nextIndex + lastQueueTracks.Count) % lastQueueTracks.Count;
        if (nextIndex < 0 || nextIndex >= lastQueueTracks.Count) return false;
        var next = lastQueueTracks[nextIndex];
        if (string.IsNullOrWhiteSpace(next.Href)) return false;
        await PlayQueueTrackAsync(next);
        return true;
    }

    private async Task PlayQueueTrackAsync(CatalogTrack track)
    {
        var href = AttachPlaylistContext(track.Href, fromQueue: true, fromPlaylist: false);
        ApplyOptimisticNowPlaying(href, track.Title, track.Subtitle, track.ThumbnailUrl, isVideo: null);
        await PlayHrefAsyncRouted(href, fromQueue: true);
    }

    // A radio list has no real end: load more songs when it runs out.
    private async Task<bool> PlayNextTrackAsync()
    {
        if (await PlayAdjacentNativeAsync(1)) return true;
        if (playlistQueueOwned) return false;
        await RefreshQueueAsync(force: true);
        return await PlayAdjacentNativeAsync(1);
    }

    private static bool IsPlaylistOrAlbumUrl(string section, string url) =>
        string.Equals(section, "playlist", StringComparison.OrdinalIgnoreCase)
        || string.Equals(section, "album", StringComparison.OrdinalIgnoreCase)
        || (url ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)
        || (url ?? "").Contains("/browse/MPR", StringComparison.OrdinalIgnoreCase);

    private void SetWebViewHostMode(WebViewHostMode mode)
    {
        WebViewHost.Visibility = Visibility.Visible;
        YoutubeWebView.Visibility = Visibility.Visible;
        YoutubeWebView.Width = double.NaN;
        YoutubeWebView.Height = double.NaN;

        if (mode == WebViewHostMode.Hidden)
        {
            WebViewHost.Width = double.NaN;
            WebViewHost.Height = double.NaN;
            WebViewHost.Margin = new Thickness(0);
            WebViewHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            WebViewHost.VerticalAlignment = VerticalAlignment.Stretch;
            WebViewHost.IsHitTestVisible = false;
            WebViewHost.Opacity = 0;
            Canvas.SetZIndex(WebViewHost, 0);
            ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
            videoCornerOverlay.Hide();
            return;
        }

        WebViewHost.IsHitTestVisible = true;
        WebViewHost.Opacity = 1;
        Canvas.SetZIndex(WebViewHost, mode == WebViewHostMode.Login ? 20 : 15);
        if (mode == WebViewHostMode.Login)
        {
            WebViewHost.Width = double.NaN;
            WebViewHost.Height = double.NaN;
            WebViewHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            WebViewHost.VerticalAlignment = VerticalAlignment.Stretch;
            WebViewHost.Margin = new Thickness(0, 48, 0, 0);
            ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), true);
            ChildWindowHelper.HideOffscreenWebViews(WindowInterop.GetHwnd(this));
            return;
        }

        if (!SyncVideoSurfaceLayout())
        {
            WebViewHost.IsHitTestVisible = false;
            WebViewHost.Opacity = 0;
            ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
            _ = SyncVideoSurfaceLayoutSoonAsync();
            return;
        }
        ShowVideoWindows();
    }

    private bool SyncVideoSurfaceLayout()
    {
        if (!IsVideoSurfaceActive() || VideoFrame.Visibility != Visibility.Visible) return false;
        if (VideoFrame.ActualWidth < 32 || VideoFrame.ActualHeight < 32) return false;
        try
        {
            LayoutPlayerVideoFrame();
            PlayerPageHost.UpdateLayout();
            VideoFrame.UpdateLayout();
            if (VideoFrame.Width < 32 || VideoFrame.Height < 32) return false;
            if (Math.Abs(VideoFrame.ActualWidth - VideoFrame.Width) > 2 || Math.Abs(VideoFrame.ActualHeight - VideoFrame.Height) > 2)
                return false;
            var transform = VideoFrame.TransformToVisual(ContentHost);
            var point = transform.TransformPoint(new Point(0, 0));
            WebViewHost.HorizontalAlignment = HorizontalAlignment.Left;
            WebViewHost.VerticalAlignment = VerticalAlignment.Top;
            const double inset = 2;
            WebViewHost.Margin = new Thickness(point.X + inset, point.Y + inset, 0, 0);
            WebViewHost.Width = Math.Max(16, VideoFrame.ActualWidth - inset * 2);
            WebViewHost.Height = Math.Max(16, VideoFrame.ActualHeight - inset * 2);
            var scale = VideoFrame.XamlRoot?.RasterizationScale ?? 1.0;
            ApplyVideoThemeCorners();
            ChildWindowHelper.SetWebViewCornerRadius(WindowInterop.GetHwnd(this), (int)Math.Round(Math.Max(0, VideoCornerRadius() - 2) * scale));
            UpdateVideoCornerOverlay(scale);
            videoCornerOverlay.Raise();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task SyncVideoSurfaceLayoutSoonAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await Task.Delay(attempt == 0 ? 16 : 40);
            if (!ShouldShowWebViewSurface())
                return;
            if (SyncVideoSurfaceLayout())
            {
                if (ShouldShowWebViewSurface())
                {
                    WebViewHost.Opacity = 1;
                    WebViewHost.IsHitTestVisible = true;
                    Canvas.SetZIndex(WebViewHost, 15);
                    ShowVideoWindows();
                }
                return;
            }
        }
    }

    private async Task ShowLoginAsync()
    {
        if (loginWindow is not null)
        {
            loginWindow.Activate();
            return;
        }

        if (webViewEnvironment is null)
        {
            await ShowInlineLoginAsync();
            return;
        }

        loginWindow = new LoginWindow(webViewEnvironment, IsDarkTheme());
        loginWindow.LoginClosed += async (_, loggedIn) =>
        {
            loginWindow = null;
            if (loggedIn)
                await FinishExternalLoginAsync();
            Activate();
        };
        loginWindow.Activate();
        await Task.CompletedTask;
    }

    private async Task ShowInlineLoginAsync()
    {
        isLoginVisible = true;
        isPlayerPageVisible = false;
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Collapsed;
        SettingsOverlay.Visibility = Visibility.Collapsed;
        LoginChrome.Visibility = Visibility.Visible;
        PageHost.IsHitTestVisible = false;
        SetWebViewHostMode(WebViewHostMode.Login);
        ApplyWebViewBackground();
        await YoutubeWebView.ExecuteScriptAsync("""
            (() => {
              const button = document.querySelector('ytmusic-settings-button button, ytmusic-settings-button, #avatar-btn, button[aria-label*="Account" i], a[href*="accounts.google.com"], ytmusic-guide-signin-promo-renderer a, a[href*="ServiceLogin"]');
              if (button) button.click();
            })()
            """);
    }

    private async Task FinishExternalLoginAsync()
    {
        pageCacheService.InvalidateAll();
        if (hiddenSessionService is not null)
        {
            var token = hiddenSessionService.BeginGeneration();
            await EnsureCatalogWebViewAsync();
            await hiddenSessionService.NavigateAsync("https://music.youtube.com/", token);
        }
        AccountAvatar.Visibility = Visibility.Collapsed;
        AccountFallbackIcon.Visibility = Visibility.Visible;
        await RefreshAccountAvatarAsync();
        await OpenNativePageAsync(currentSection == "player" ? "home" : currentSection, currentSection == "player" ? "https://music.youtube.com/" : currentUrl, pushHistory: false, forceRefresh: true);
    }

    private async Task TryFinishLoginAsync()
    {
        if (!isLoginVisible || playerService is null) return;
        var url = await playerService.ReadCurrentUrlAsync();
        if (!YoutubeUrlHelper.IsYoutubeMusicUrl(url)) return;
        var avatarUrl = await playerService.ReadAccountAvatarAsync();
        if (string.IsNullOrWhiteSpace(avatarUrl)) return;
        await CloseLoginAsync();
    }

    private async Task CloseLoginAsync()
    {
        isLoginVisible = false;
        LoginChrome.Visibility = Visibility.Collapsed;
        PageHost.IsHitTestVisible = true;
        NativePageScrollViewer.Visibility = Visibility.Visible;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        pageCacheService.InvalidateAll();
        await OpenNativePageAsync(currentSection == "player" ? "home" : currentSection, currentSection == "player" ? "https://music.youtube.com/" : currentUrl, pushHistory: false, forceRefresh: true);
    }

    private void OnNativeShelfWheel(object sender, PointerRoutedEventArgs e) => ScrollNativePageByWheel(e);

    private void OnNativePageScrollWheel(object sender, PointerRoutedEventArgs e) => ScrollNativePageByWheel(e);

    private void ScrollNativePageByWheel(PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(NativePageScrollViewer).Properties.MouseWheelDelta;
        NativePageScrollViewer.ChangeView(null, NativePageScrollViewer.VerticalOffset - delta, null, true);
        e.Handled = true;
    }

    private void OnScriptDialogOpening(CoreWebView2 sender, CoreWebView2ScriptDialogOpeningEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Accept();
        deferral.Complete();
    }

    private bool IsDarkTheme() => ThemeHelper.IsDark(settingsService.Settings.Window.Theme);

    private Brush GetThemeBrush(string key) => ThemeHelper.GetBrush(key, IsDarkTheme());

    private void ApplyFont(string fontName)
    {
        settingsService.Settings.Window.FontFamily = FontHelper.Options.Contains(fontName, StringComparer.OrdinalIgnoreCase) ? fontName : "Outfit";
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
    }

    private void ApplyTheme(string themeName)
    {
        var resolved = string.IsNullOrWhiteSpace(themeName) ? "light" : themeName;
        if (string.Equals(resolved, "light-theme", StringComparison.OrdinalIgnoreCase)) resolved = "light";
        if (string.Equals(resolved, "dark-theme", StringComparison.OrdinalIgnoreCase)) resolved = "dark";
        var isDark = ThemeHelper.IsDark(resolved);
        settingsService.Settings.Window.Theme = resolved;
        ThemePluginService.Apply(resolved);
        ApplyVideoThemeCorners();
        ApplyShellTheme(isDark);
        injectionService.IsDarkTheme = isDark;
        ThemeIcon.Icon = isDark ? "theme-dark" : "theme";
        ApplyTitleBarButtonColors();
        ApplyWebViewBackground();
        if (isWebViewReady)
        {
            _ = injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
            _ = pluginHost.NotifyNativeEventAsync("theme", JsonSerializer.Serialize(new { theme = settingsService.Settings.Window.Theme }));
        }
        if (currentPage is not null && !isLoginVisible)
            _ = ShowCatalogPageAsync(currentPage, animate: false);
        if (isPlayerPageVisible && lastQueueTracks.Count > 0)
            RenderQueue(lastQueueTracks.ToList(), force: true);
    }

    private async Task ApplyThemeAsync(string themeName)
    {
        var resolved = string.IsNullOrWhiteSpace(themeName) ? "light" : themeName;
        if (string.Equals(resolved, "light-theme", StringComparison.OrdinalIgnoreCase)) resolved = "light";
        if (string.Equals(resolved, "dark-theme", StringComparison.OrdinalIgnoreCase)) resolved = "dark";
        var isDark = ThemeHelper.IsDark(resolved);
        settingsService.Settings.Window.Theme = resolved;
        ThemePluginService.Apply(resolved);
        ApplyVideoThemeCorners();
        ApplyShellTheme(isDark);
        injectionService.IsDarkTheme = isDark;
        ThemeIcon.Icon = isDark ? "theme-dark" : "theme";
        ApplyTitleBarButtonColors();
        ApplyWebViewBackground();
        if (isWebViewReady)
        {
            await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
            _ = pluginHost.NotifyNativeEventAsync("theme", JsonSerializer.Serialize(new { theme = settingsService.Settings.Window.Theme }));
        }
        if (currentPage is not null && !isLoginVisible)
            await ShowCatalogPageAsync(currentPage, animate: false);
        if (isPlayerPageVisible && lastQueueTracks.Count > 0)
            RenderQueue(lastQueueTracks.ToList(), force: true);
        RootGrid.UpdateLayout();
        TitleBarHost.UpdateLayout();
        PlayerPageHost.UpdateLayout();
        PlayerBarBorder.UpdateLayout();
        videoCornerOverlay.Hide();
        ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
    }

    private void ApplyShellTheme(bool isDark)
    {
        ThemeHelper.ApplyElementTheme(ThemeRevealHost, isDark);
        RootGrid.RequestedTheme = ElementTheme.Default;
        ThemeHelper.ApplyElementTheme(RootGrid, isDark);
        ThemeHelper.ApplyElementTheme(TitleBarHost, isDark);
        ThemeHelper.ApplyElementTheme(PageHost, isDark);
        ThemeHelper.ApplyElementTheme(PlayerPageHost, isDark);
        ThemeHelper.ApplyElementTheme(SettingsOverlay, isDark);
        ThemeHelper.ApplyAccentControls(isDark);
        ThemeHelper.ApplySettingsText(SettingsOverlay, isDark);
        ThemeHelper.ApplyTextBoxColors(SearchBox, isDark);
        RootGrid.Background = GetThemeBrush("LeafBackgroundBrush");
        TitleBarHost.Background = GetThemeBrush("LeafBackgroundBrush");
        PageHost.Background = GetThemeBrush("LeafBackgroundBrush");
        SettingsOverlay.Background = GetThemeBrush("LeafBackgroundBrush");
        LoginChrome.Background = GetThemeBrush("LeafBackgroundBrush");
        RailBorder.Background = GetThemeBrush("LeafSurfaceBrush");
        RailBorder.BorderBrush = GetThemeBrush("LeafBorderBrush");
        PlayerBarBorder.Background = GetThemeBrush("LeafSurfaceBrush");
        PlayerBarBorder.BorderBrush = GetThemeBrush("LeafBorderBrush");
        SearchBorderHost.BorderBrush = GetThemeBrush("LeafBorderBrush");
        PlayerTitle.Foreground = GetThemeBrush("LeafTextBrush");
        PlayerChannel.Foreground = GetThemeBrush("LeafMutedTextBrush");
        PlayerPageTitle.Foreground = GetThemeBrush("LeafTextBrush");
        PlayerPageChannel.Foreground = GetThemeBrush("LeafMutedTextBrush");
        PlayerModeToggle.Background = GetThemeBrush("LeafSurfaceBrush");
        PlayerModeToggle.BorderBrush = GetThemeBrush("LeafBorderBrush");
        PlayerModeThumb.Background = GetThemeBrush("LeafAccentBrush");
        PlayerModeAudioText.Foreground = GetThemeBrush("LeafTextBrush");
        PlayerModeVideoText.Foreground = GetThemeBrush("LeafTextBrush");
        AutoplayToggle.Background = GetThemeBrush("LeafSurfaceBrush");
        AutoplayToggle.BorderBrush = GetThemeBrush("LeafBorderBrush");
        AutoplayToggleText.Foreground = GetThemeBrush("LeafTextBrush");
        VideoFrame.Background = GetThemeBrush("LeafDeepBrush");
        VideoFrame.BorderBrush = GetThemeBrush("LeafAccentBrush");
        PageStatusText.Foreground = GetThemeBrush("LeafMutedTextBrush");
        PositionText.Foreground = GetThemeBrush("LeafMutedTextBrush");
        DurationText.Foreground = GetThemeBrush("LeafMutedTextBrush");
        MediaIdText.Foreground = GetThemeBrush("LeafTextBrush");
        ProgressWaveTrack.Stroke = GetThemeBrush("LeafDeepBrush");
        ProgressWaveFill.Stroke = GetThemeBrush("LeafPrimaryBrush");
        VolumeWaveTrack.Stroke = GetThemeBrush("LeafDeepBrush");
        VolumeWaveFill.Stroke = GetThemeBrush("LeafPrimaryBrush");
        ThemeHelper.ApplyShellIconColors(RootGrid, isDark);
        ThemeHelper.ApplyLeafIcons(RootGrid);
        ThemeHelper.ApplyLeafIcons(TitleBarHost);
    }

    private void ApplyTitleBarButtonColors()
    {
        var titleBar = WindowInterop.GetAppWindow(this).TitleBar;
        var foreground = IsDarkTheme()
            ? Windows.UI.Color.FromArgb(255, 228, 232, 216)
            : Windows.UI.Color.FromArgb(255, 42, 52, 38);
        var hover = IsDarkTheme()
            ? Windows.UI.Color.FromArgb(255, 62, 74, 56)
            : Windows.UI.Color.FromArgb(255, 151, 165, 134);
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedForegroundColor = foreground;
        titleBar.ButtonBackgroundColor = Windows.UI.Color.FromArgb(0, 0, 0, 0);
        titleBar.ButtonHoverBackgroundColor = hover;
        titleBar.ButtonPressedBackgroundColor = hover;
        titleBar.ButtonInactiveBackgroundColor = Windows.UI.Color.FromArgb(0, 0, 0, 0);
    }

    private void ApplyWebViewBackground()
    {
        try
        {
            YoutubeWebView.DefaultBackgroundColor = IsDarkTheme()
                ? Windows.UI.Color.FromArgb(255, 42, 51, 40)
                : Windows.UI.Color.FromArgb(255, 183, 194, 168);
        }
        catch
        {
        }
    }

    private async void OnThemeClicked(object sender, RoutedEventArgs e)
    {
        await ToggleThemeAsync(IsDarkTheme() ? "light" : "dark");
    }

    private async Task ToggleThemeAsync(string themeName)
    {
        if (isThemeRevealAnimating) return;
        isThemeRevealAnimating = true;
        videoCornerOverlay.Hide();
        ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
        try
        {
            await MotionHelper.RevealCircleAsync(RootGrid, expand: false);
            await ApplyThemeAsync(themeName);
            RenderLookLists();
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
            settingsService.Save();
            RootGrid.UpdateLayout();
            if (IsVideoSurfaceActive())
            {
                PlayerPageHost.UpdateLayout();
                VideoFrame.UpdateLayout();
            }
            await Task.Delay(32);
            await MotionHelper.RevealCircleAsync(RootGrid, expand: true);
        }
        finally
        {
            isThemeRevealAnimating = false;
            if (ShouldShowWebViewSurface())
                ShowVideoWindows();
        }
    }

    private async Task NavigateAndSeekAsync(string url, int seconds)
    {
        if (YoutubeUrlHelper.IsWatchUrl(url))
            await PlayHrefAsync(url);
        else
            await OpenNativePageAsync(YoutubeUrlHelper.SectionForUrl(url), url, pushHistory: true);
        await Task.Delay(1800);
        if (playerService is not null && seconds > 0) await playerService.SeekToSecondsAsync(seconds);
    }

    private void ShowFromTray()
    {
        var hwnd = WindowInterop.GetHwnd(this);
        WindowInterop.ShowWindow(hwnd, WindowInterop.SwRestore);
        WindowInterop.ShowWindow(hwnd, WindowInterop.SwShow);
        Activate();
    }

    private void HideToTray()
    {
        videoCornerOverlay.Hide();
        WindowInterop.ShowWindow(WindowInterop.GetHwnd(this), WindowInterop.SwHide);
    }

    private void QuitApp()
    {
        App.IsQuitting = true;
        lastPlayedStore.Track(lastNowPlaying, isStopping: true);
        trayService?.Dispose();
        discordService?.Dispose();
        mediaControlsService?.Dispose();
        Close();
        Application.Current.Exit();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (App.IsQuitting) return;
        args.Cancel = true;
        HideToTray();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        pollTimer?.Stop();
        keepAliveTimer?.Stop();
        lastDiscordPresenceKey = "";
        waveTimer?.Stop();
        barMotionTimer?.Stop();
        webViewHideTimer?.Stop();
        videoLayoutTimer?.Stop();
        trayService?.Dispose();
        discordService?.Dispose();
        mediaControlsService?.Dispose();
        videoCornerOverlay.Dispose();
    }

    private void OnHomeClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(() => OpenNativePageAsync("home", "https://music.youtube.com/", pushHistory: true));
    private void OnExploreClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(() => OpenNativePageAsync("explore", "https://music.youtube.com/explore", pushHistory: true));
    private void OnLibraryClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(async () =>
    {
        if (!await EnsureLoggedInAsync()) return;
        await OpenNativePageAsync("library", LibraryUrlForTab(libraryTab), pushHistory: true);
    });
    private void OnSettingsClicked(object sender, RoutedEventArgs e)
    {
        _ = LeaveLoginThenAsync(() =>
        {
            SetWebViewHostMode(WebViewHostMode.Hidden);
            if (currentSection != "settings")
            {
                settingsReturnSection = currentSection == "player" ? playerReturnSection : currentSection;
                settingsReturnUrl = currentSection == "player" ? playerReturnUrl : currentUrl;
                history.Push(new NativeRoute { Section = settingsReturnSection, Url = settingsReturnUrl });
            }
            currentSection = "settings";
            isPlayerPageVisible = false;
            NativePageScrollViewer.Visibility = Visibility.Collapsed;
            PlayerPageHost.Visibility = Visibility.Collapsed;
            SettingsOverlay.Visibility = Visibility.Visible;
            ThemeHelper.ApplyElementTheme(SettingsOverlay, IsDarkTheme());
            ThemeHelper.ApplySettingsText(SettingsOverlay, IsDarkTheme());
            MotionHelper.DropIn(SettingsOverlay, 0);
            return Task.CompletedTask;
        });
    }

    private async Task LeaveLoginThenAsync(Func<Task> next)
    {
        if (loginWindow is not null)
        {
            loginWindow.Close();
            loginWindow = null;
        }
        if (isLoginVisible)
            await CloseLoginAsync();
        await next();
    }
    private async void OnAccountClicked(object sender, RoutedEventArgs e) => await ShowLoginAsync();

    private void RefreshMediaIdButton()
    {
        var id = MediaIdHelper.ReadDisplayId(currentUrl, lastNowPlaying?.VideoId);
        MediaIdText.Text = id;
        MediaIdButton.Visibility = string.IsNullOrWhiteSpace(id) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnCopyRawUrlClicked(object sender, RoutedEventArgs e) => CopyMediaUrl(false);

    private void OnCopyLeafUrlClicked(object sender, RoutedEventArgs e) => CopyMediaUrl(true);

    private void CopyMediaUrl(bool leaf)
    {
        var urls = MediaIdHelper.BuildUrls(MediaIdText.Text);
        var value = leaf ? urls.LeafUrl : urls.RawUrl;
        if (string.IsNullOrWhiteSpace(value)) return;
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(value);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
    }
    private async void OnCloseLoginClicked(object sender, RoutedEventArgs e) => await CloseLoginAsync();
    private async void OnBackClicked(object sender, RoutedEventArgs e)
    {
        if (isLoginVisible)
        {
            await CloseLoginAsync();
            return;
        }
        if (SettingsOverlay.Visibility == Visibility.Visible)
        {
            SettingsOverlay.Visibility = Visibility.Collapsed;
            NativePageScrollViewer.Visibility = Visibility.Visible;
            await OpenNativePageAsync(settingsReturnSection, settingsReturnUrl, pushHistory: false);
            return;
        }
        if (history.Count == 0)
        {
            await OpenNativePageAsync("home", "https://music.youtube.com/", pushHistory: false);
            return;
        }
        var previous = history.Pop();
        if (previous.Section == "player")
            await ShowPlayerPageAsync();
        else
            await OpenNativePageAsync(previous.Section, previous.Url, pushHistory: false);
    }
    private async void OnReloadClicked(object sender, RoutedEventArgs e)
    {
        pageCacheService.Invalidate(CacheKeyFor(currentSection, currentUrl));
        if (isPlayerPageVisible)
        {
            lastQueueSignature = "";
            await RefreshQueueAsync(force: true);
            return;
        }
        await OpenNativePageAsync(currentSection, currentUrl, pushHistory: false, forceRefresh: true);
    }
    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        var query = SearchBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(query)) return;
        searchTab = "all";
        _ = LeaveLoginThenAsync(() => OpenNativePageAsync("search", searchUi.UrlFor(query), pushHistory: true));
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchBox.FocusState == FocusState.Unfocused) return;
        UiSoundPlayer.PlayKey();
        MotionHelper.SearchPunch(SearchBorderHost);
    }

    private void ShowVideoWindows()
    {
        ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), true);
        ChildWindowHelper.HideOffscreenWebViews(WindowInterop.GetHwnd(this));
        if (IsVideoSurfaceActive())
        {
            SyncVideoSurfaceLayout();
            videoCornerOverlay.Raise();
        }
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        UiSoundPlayer.PlayKey();
    }
    private async void OnPlayerPreviewTapped(object sender, TappedRoutedEventArgs e)
    {
        if (isPlayerPageVisible) await HidePlayerPageAsync();
        else await ShowPlayerPageAsync();
    }

    private async Task HidePlayerPageAsync()
    {
        if (!isPlayerPageVisible) return;
        isPlayerPageVisible = false;
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        PlayerPageHost.Opacity = 1;
        PlayerPageHost.IsHitTestVisible = true;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        await RunPlayerRevealAsync("player close", SwitchToCatalogPageAsync);
        if (history.Count > 0 && history.Peek().Section == playerReturnSection)
            history.Pop();
    }

    private async Task SwitchToCatalogPageAsync()
    {
        await MotionHelper.RevealCircleAsync(PageHost, expand: false);
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Visible;
        currentSection = playerReturnSection;
        currentUrl = playerReturnUrl;
        await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
        if (currentPage is not null)
        {
            ApplySavedTrackOrder(currentPage);
            if (NativePageContent.Children.Count == 0)
                await ShowCatalogPageAsync(currentPage, animate: false);
        }
        else
            await OpenNativePageAsync(playerReturnSection, playerReturnUrl, pushHistory: false);
    }

    private async void OnPlayerModeToggleTapped(object sender, TappedRoutedEventArgs e)
    {
        var width = PlayerModeToggle.ActualWidth > 0 ? PlayerModeToggle.ActualWidth : 196;
        var point = e.GetPosition(PlayerModeToggle);
        var wantVideo = point.X >= width / 2;
        if (wantVideo == settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture)
            wantVideo = !settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        await SetVideoPreferenceAsync(wantVideo);
    }

    private async void OnAutoplayTapped(object sender, TappedRoutedEventArgs e)
    {
        settingsService.Settings.YoutubeMusic.IsAutoplayEnabled = !settingsService.Settings.YoutubeMusic.IsAutoplayEnabled;
        settingsService.Save();
        UpdateAutoplayToggle();
        await SyncAutoplayAsync();
    }

    private async Task SetVideoPreferenceAsync(bool wantVideo)
    {
        settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture = wantVideo;
        VideoModeToggle.IsOn = wantVideo;
        settingsService.Save();
        injectionService.IsVideoModeWanted = wantVideo;
        UpdatePlayerModeToggle(animate: true);
        ApplyPlayerSurfaceMode();
        await injectionService.SetVideoModeAsync(YoutubeWebView, wantVideo);
        if (playerService is not null)
        {
            var nowPlaying = await ReadNowPlayingAsync();
            if (nowPlaying is not null)
            {
                lastNowPlaying = nowPlaying;
                RefreshMediaIdButton();
            }
        }
        ApplyPlayerSurfaceMode();
    }

    private bool ToggleShowsVideo() =>
        settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;

    private float ToggleThumbTravel()
    {
        var innerWidth = PlayerModeToggle.ActualWidth - PlayerModeToggle.BorderThickness.Left - PlayerModeToggle.BorderThickness.Right;
        if (innerWidth <= 0) innerWidth = 194;
        var thumbWidth = PlayerModeThumb.ActualWidth > 0 ? PlayerModeThumb.ActualWidth : 94;
        var inset = PlayerModeThumb.Margin.Left > 0 ? PlayerModeThumb.Margin.Left : 4;
        return (float)Math.Max(0, innerWidth - inset - thumbWidth - inset);
    }

    private void UpdatePlayerModeToggle(bool animate)
    {
        var showVideo = ToggleShowsVideo();
        PlayerModeAudioText.Opacity = showVideo ? 0.55 : 1;
        PlayerModeVideoText.Opacity = showVideo ? 1 : 0.55;
        if (lastToggleShowsVideo == showVideo) return;
        MotionHelper.SlideToggleThumb(PlayerModeThumb, showVideo, ToggleThumbTravel(), animate && lastToggleShowsVideo is not null);
        lastToggleShowsVideo = showVideo;
    }

    private void UpdateAutoplayToggle()
    {
        AutoplayToggleText.Text = settingsService.Settings.YoutubeMusic.IsAutoplayEnabled ? "autoplay on" : "autoplay off";
        AutoplayToggle.Opacity = settingsService.Settings.YoutubeMusic.IsAutoplayEnabled ? 1 : 0.6;
    }

    private async Task SyncAutoplayAsync()
    {
        var literal = settingsService.Settings.YoutubeMusic.IsAutoplayEnabled ? "true" : "false";
        await YoutubeWebView.ExecuteScriptAsync($"typeof window.__leafSetAutoplay === 'function' && window.__leafSetAutoplay({literal})");
    }

    private void EnablePlaylistDrag(Button button, CatalogTrack track)
    {
        button.Tag = track;
    }

    private static void ApplyLocalTrackOrder(CatalogPage page, IReadOnlyList<CatalogTrack> localOrder)
    {
        if (page.Tracks.Count == 0 || localOrder.Count == 0) return;
        var remaining = page.Tracks.ToList();
        var ordered = new List<CatalogTrack>();
        foreach (var local in localOrder)
        {
            var index = IndexOfTrack(remaining, local);
            if (index < 0) continue;
            ordered.Add(remaining[index]);
            remaining.RemoveAt(index);
        }
        ordered.AddRange(remaining);
        page.Tracks = ordered;
    }

    private static int IndexOfTrack(IList<CatalogTrack> items, CatalogTrack track)
    {
        var index = items.IndexOf(track);
        if (index >= 0) return index;
        for (var i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Href, track.Href, StringComparison.OrdinalIgnoreCase)
                && string.Equals(items[i].Title, track.Title, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private async void OnPlaylistSaveClicked(object sender, RoutedEventArgs e)
    {
        await ApplyAccountPageActionAsync("save");
    }

    private async void OnPlaylistLikeClicked(object sender, RoutedEventArgs e)
    {
        await ApplyAccountPageActionAsync("like");
    }

    private async void OnProfileSubscribeClicked(object sender, RoutedEventArgs e)
    {
        await ApplyAccountPageActionAsync("subscribe");
    }

    private async Task ApplyAccountPageActionAsync(string action)
    {
        if (!await EnsureLoggedInAsync()) return;
        var clicked = await catalogScrapeService.ClickPageActionAsync(CatalogView, action);
        if (!clicked || currentPage is null) return;
        pageCacheService.Invalidate(CacheKeyFor(currentSection, currentUrl));
        pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("playlists")));
        pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("albums")));
        pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("songs")));
        await OpenNativePageAsync(currentSection, currentUrl, pushHistory: false, forceRefresh: true);
    }

    private async Task<bool> EnsureLoggedInAsync()
    {
        await RefreshAccountAvatarAsync();
        if (!string.IsNullOrWhiteSpace(accountAvatarUrl) || !string.IsNullOrWhiteSpace(accountName))
            return true;
        await ShowLoginAsync();
        return false;
    }

    private async void OnProfileTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab } || currentPage is null) return;
        profileTab = tab;
        await ShowCatalogPageAsync(currentPage, animate: false);
    }

    private async void OnLibraryTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab }) return;
        libraryTab = tab;
        await OpenNativePageAsync("library", LibraryUrlForTab(tab), pushHistory: true, forceRefresh: false);
    }

    private async void OnSearchTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab }) return;
        searchTab = tab;
        await OpenNativePageAsync("search", currentUrl, pushHistory: false);
    }

    private void UpdateInnerTubeDump()
    {
        if (InnerTubeDumpText is null) return;
        InnerTubeDumpText.Text = innerTubeClient.LastEndpoint + " " + innerTubeClient.LastRequestId
            + " · " + innerTubeClient.LastByteCount + " bytes\n"
            + innerTubeClient.LastJsonPreview;
    }

    private static string LibraryUrlForTab(string tab) => tab switch
    {
        "songs" => "https://music.youtube.com/library/songs",
        "albums" => "https://music.youtube.com/library/albums",
        "artists" => "https://music.youtube.com/library/artists",
        _ => "https://music.youtube.com/library/playlists",
    };

    private string CacheKeyFor(string section, string url) =>
        section + ":v14:" + YoutubeUrlHelper.Normalize(url) + (string.Equals(section, "search", StringComparison.OrdinalIgnoreCase) ? ":" + searchTab : "");

    private static string ResolveNowPlayingThumbnail(NowPlaying nowPlaying)
    {
        if (!string.IsNullOrWhiteSpace(nowPlaying.ThumbnailUrl) && !nowPlaying.ThumbnailUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return nowPlaying.ThumbnailUrl;
        if (!string.IsNullOrWhiteSpace(nowPlaying.VideoId))
            return "https://i.ytimg.com/vi/" + nowPlaying.VideoId + "/hqdefault.jpg";
        return "";
    }

    private static bool CachedPageMatchesRequest(CatalogPage page, string url) =>
        YoutubeUrlHelper.PageMatchesRequest(page.Kind, page.Href, url)
        || (!string.IsNullOrWhiteSpace(page.RequestedHref)
            && YoutubeUrlHelper.IsSame(YoutubeUrlHelper.CanonicalizeHref(page.RequestedHref), YoutubeUrlHelper.CanonicalizeHref(url))
            && (page.Tracks.Count > 0 || page.Shelves.Count > 0));

    private static bool nativeHasContent(CatalogPage page) =>
        page.Shelves.Any(shelf => shelf.Cards.Count > 0)
        || page.Tracks.Count > 0
        || (string.Equals(page.Kind, "profile", StringComparison.OrdinalIgnoreCase)
            && (!string.IsNullOrWhiteSpace(page.Title) || !string.IsNullOrWhiteSpace(page.AvatarUrl) || !string.IsNullOrWhiteSpace(page.BannerUrl)));

    private static bool SearchCacheHasArt(string section, CatalogPage page) =>
        !string.Equals(section, "search", StringComparison.OrdinalIgnoreCase) || HiddenSessionService.SearchPageHasArt(page);

    private static bool HasPlayableCards(CatalogPage page)
    {
        if (page.Kind is not "detail" and not "library" and not "search") return true;
        var hrefs = page.Tracks.Select(track => track.Href).Concat(page.Shelves.SelectMany(shelf => shelf.Cards.Select(card => card.Href)));
        return hrefs.Any(href => YoutubeUrlHelper.IsWatchUrl(href) || (!string.IsNullOrWhiteSpace(href) && href.Contains("v=", StringComparison.OrdinalIgnoreCase)))
            || page.Shelves.Any(shelf => shelf.Cards.Any(card => !YoutubeUrlHelper.IsWatchUrl(card.Href) && !string.IsNullOrWhiteSpace(card.Href)));
    }

    private async void OnPlayPauseClicked(object sender, RoutedEventArgs e) => await OnMediaPlayPause();
    private async void OnNextClicked(object sender, RoutedEventArgs e) => await OnMediaNext();
    private async void OnPreviousClicked(object sender, RoutedEventArgs e) => await OnMediaPrevious();
    private async void OnPlayerChannelTapped(object sender, TappedRoutedEventArgs e)
    {
        var channel = lastNowPlaying?.Channel ?? "";
        var match = currentPage?.Tracks.Concat(currentPage.Shelves.SelectMany(shelf => shelf.Cards).Select(card => new CatalogTrack { Title = card.Title, Subtitle = card.Subtitle, ChannelHref = card.ChannelHref })).FirstOrDefault(track => string.Equals(track.Subtitle, channel, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(track.ChannelHref));
        if (!string.IsNullOrWhiteSpace(match?.ChannelHref))
            await OpenNativePageAsync("profile", match.ChannelHref, pushHistory: true);
    }

    private async void OnLikeClicked(object sender, RoutedEventArgs e)
    {
        if (!await EnsureLoggedInAsync()) return;
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.ClickLikeAsync();
        else if (playerService is not null)
            await playerService.ClickLikeAsync();
    }
    private void OnLoopClicked(object sender, RoutedEventArgs e)
    {
        var settings = settingsService.Settings.YoutubeMusic;
        settings.RepeatMode = settings.RepeatMode.Next();
        LoopIcon.Icon = settings.RepeatMode.IconName();
        settingsService.Save();
    }
    private async void OnMuteClicked(object sender, RoutedEventArgs e)
    {
        if (playerService is null) return;
        var nextMuted = !playerService.LastMuted;
        await playerService.SetMutedAsync(nextMuted);
        if (youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.SetMutedAsync(nextMuted);
        MuteIcon.Icon = nextMuted ? "unmute" : "mute";
        settingsService.Settings.YoutubeMusic.IsMuted = nextMuted;
        settingsService.Save();
    }
    private void OnProgressPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        playerBarController.BeginSeek(ProgressHitHost, e, ProgressSlider, DrawWaveBars);
        progressTarget = ProgressSlider.Value;
        UpdateSeekTooltip(ProgressSlider.Value);
    }

    private void OnProgressPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        playerBarController.MoveSeek(ProgressHitHost, e, ProgressSlider, DrawWaveBars, UpdateSeekTooltip);
        if (playerBarController.IsSeeking)
            progressTarget = ProgressSlider.Value;
    }

    private void UpdateSeekTooltip(double fraction)
    {
        var duration = lastNowPlaying?.DurationSeconds ?? 0;
        var label = duration > 0 ? FormatTime(fraction * duration) : FormatTime(0);
        ToolTipService.SetToolTip(ProgressHitHost, label);
    }

    private async void OnProgressPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        await FinishSeekAsync(e);
    }

    private async void OnProgressPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (PointerBarHelper.IsLeftButtonPressed(ProgressHitHost, e)) return;
        await FinishSeekAsync(e);
    }

    private async Task FinishSeekAsync(PointerRoutedEventArgs e)
    {
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.SeekToFractionAsync(ProgressSlider.Value);
        await playerBarController.FinishSeekAsync(ProgressHitHost, e, ProgressSlider, youtubePlayerActive ? null : playerService, DrawWaveBars);
        progressTarget = ProgressSlider.Value;
        if (songToResume is not null) songToResume.PositionSeconds = ProgressSlider.Value * songToResume.DurationSeconds;
    }

    private async Task RefreshAccountAvatarAsync()
    {
        if (playerService is null) return;
        var loggedInRaw = await WebViewJson.ExecuteStringAsync(YoutubeWebView, """
            (() => {
              const cfg = window.ytcfg && window.ytcfg.data_ ? window.ytcfg.data_ : {};
              return cfg.LOGGED_IN === true || cfg.LOGGED_IN === 'true' || cfg.LOGGED_IN === 1 ? 'true' : 'false';
            })()
            """);
        var loggedIn = string.Equals(loggedInRaw, "true", StringComparison.OrdinalIgnoreCase);
        if (!loggedIn)
        {
            accountName = "";
            accountAvatarUrl = "";
            AccountAvatar.Visibility = Visibility.Collapsed;
            AccountFallbackIcon.Visibility = Visibility.Visible;
            UpdateLibraryRailVisibility();
            return;
        }
        var avatarUrl = await playerService.ReadAccountAvatarAsync();
        var name = await WebViewJson.ExecuteStringAsync(YoutubeWebView, """
            (() => {
              const cfg = window.ytcfg && window.ytcfg.data_ ? window.ytcfg.data_ : {};
              return cfg.ACCOUNT_NAME || cfg.USER_ACCOUNT_NAME || cfg.LOGGED_IN_USER_NAME || '';
            })()
            """);
        var hadName = !string.IsNullOrWhiteSpace(accountName);
        if (!string.IsNullOrWhiteSpace(name)) accountName = name.Trim();
        UpdateLibraryRailVisibility();
        if (!hadName && !string.IsNullOrWhiteSpace(accountName) && currentPage?.Kind == "home" && !isPlayerPageVisible && !isLoginVisible && SettingsOverlay.Visibility != Visibility.Visible)
            await ShowCatalogPageAsync(currentPage, animate: false);
        if (string.IsNullOrWhiteSpace(avatarUrl))
        {
            if (string.IsNullOrWhiteSpace(accountName))
            {
                accountAvatarUrl = "";
                AccountAvatar.Visibility = Visibility.Collapsed;
                AccountFallbackIcon.Visibility = Visibility.Visible;
            }
            return;
        }
        accountAvatarUrl = avatarUrl;
        if (AccountAvatar.Visibility == Visibility.Visible && AccountAvatar.Background is ImageBrush) return;
        var bitmap = await ImageCache.GetAsync(avatarUrl, DispatcherQueue);
        if (bitmap is null) return;
        AccountAvatar.Background = new ImageBrush { ImageSource = bitmap, Stretch = Stretch.UniformToFill };
        AccountAvatar.Visibility = Visibility.Visible;
        AccountFallbackIcon.Visibility = Visibility.Collapsed;
        UpdateLibraryRailVisibility();
    }

    private void UpdateLibraryRailVisibility()
    {
        var loggedIn = !string.IsNullOrWhiteSpace(accountAvatarUrl) || !string.IsNullOrWhiteSpace(accountName);
        LibraryRailButton.Visibility = loggedIn ? Visibility.Visible : Visibility.Collapsed;
    }
    private void OnVolumePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        playerBarController.BeginVolume(VolumeHitHost, e);
        _ = ApplyActiveVolumeFromPointerAsync(e);
    }

    private void OnVolumePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!playerBarController.IsVolumeDragging || !PointerBarHelper.IsLeftButtonPressed(VolumeHitHost, e)) return;
        _ = ApplyActiveVolumeFromPointerAsync(e);
    }

    private async Task ApplyActiveVolumeFromPointerAsync(PointerRoutedEventArgs e)
    {
        await playerBarController.ApplyVolumeFromPointerAsync(VolumeHitHost, e, VolumeSlider, SettingsVolumeSlider, playerService, DrawWaveBars);
        volumeTarget = VolumeSlider.Value;
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.SetVolumeAsync(VolumeSlider.Value);
    }

    private async void OnVolumePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        await playerBarController.FinishVolumeAsync(
            VolumeHitHost,
            e,
            VolumeSlider,
            SettingsVolumeSlider,
            playerService,
            DrawWaveBars,
            volumeLevel =>
            {
                settingsService.Settings.YoutubeMusic.VolumeLevel = volumeLevel;
                settingsService.Save();
            });
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.SetVolumeAsync(VolumeSlider.Value);
    }

    private async void OnVolumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (playerBarController.IsSyncing || playerService is null) return;
        if (!ReferenceEquals(sender, SettingsVolumeSlider)) return;
        playerBarController.IsSyncing = true;
        VolumeSlider.Value = e.NewValue;
        SettingsVolumeSlider.Value = e.NewValue;
        playerBarController.IsSyncing = false;
        volumeTarget = e.NewValue;
        DrawWaveBars();
        await playerService.SetVolumeAsync(e.NewValue);
        if (youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.SetVolumeAsync(e.NewValue);
        settingsService.Settings.YoutubeMusic.VolumeLevel = e.NewValue;
        settingsService.Save();
    }
    private void RenderPluginList()
    {
        PluginListHost.Children.Clear();
        foreach (var plugin in pluginHost.Plugins)
        {
            if (ThemePluginService.ListThemes().Any(theme => string.Equals(theme.Id, plugin.Id, StringComparison.OrdinalIgnoreCase)))
                continue;
            if (HoverMotionRegistry.List().Any(motion => string.Equals(motion.Id, plugin.Id, StringComparison.OrdinalIgnoreCase)))
                continue;
            var toggle = new ToggleSwitch
            {
                Header = plugin.Name,
                IsOn = plugin.IsEnabled,
                OnContent = "on",
                OffContent = "off",
            };
            toggle.Toggled += (_, _) =>
            {
                plugin.SetEnabled(toggle.IsOn);
                if (plugin.Id == "discord")
                {
                    discordService?.SetEnabled(toggle.IsOn);
                    settingsService.Settings.DiscordRichPresence.IsEnabledByDefault = toggle.IsOn;
                    settingsService.Save();
                }
            };
            PluginListHost.Children.Add(toggle);
        }
    }

    private void RenderLookLists()
    {
        ThemeListHost.Children.Clear();
        foreach (var theme in ThemePluginService.ListThemes())
        {
            var currentTheme = settingsService.Settings.Window.Theme;
            if (string.Equals(currentTheme, "light-theme", StringComparison.OrdinalIgnoreCase)) currentTheme = "light";
            if (string.Equals(currentTheme, "dark-theme", StringComparison.OrdinalIgnoreCase)) currentTheme = "dark";
            var selected = string.Equals(currentTheme, theme.Id, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = theme.Name,
                Tag = theme.Id,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = double.NaN,
                MinWidth = 120,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Opacity = selected ? 1 : 0.55,
                Foreground = GetThemeBrush("LeafTextBrush"),
            };
            button.Click += OnThemeChoiceClicked;
            ThemeListHost.Children.Add(button);
        }

        FontListHost.Children.Clear();
        foreach (var fontName in FontHelper.Options)
        {
            var selected = string.Equals(settingsService.Settings.Window.FontFamily, fontName, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = fontName,
                Tag = fontName,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = double.NaN,
                MinWidth = 120,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FontFamily = FontHelper.Resolve(fontName),
                Opacity = selected ? 1 : 0.55,
                Foreground = GetThemeBrush("LeafTextBrush"),
            };
            button.Click += OnFontChoiceClicked;
            FontListHost.Children.Add(button);
        }

        HoverMotionRegistry.Reload();
        HoverMotionListHost.Children.Clear();
        foreach (var motion in HoverMotionRegistry.List())
        {
            var selected = string.Equals(settingsService.Settings.Window.HoverMotion, motion.Id, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = motion.Name,
                Tag = motion.Id,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = double.NaN,
                MinWidth = 120,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Opacity = selected ? 1 : 0.55,
                Foreground = GetThemeBrush("LeafTextBrush"),
            };
            button.Click += OnHoverMotionChoiceClicked;
            HoverMotionListHost.Children.Add(button);
        }
    }

    private void OnHoverMotionChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string motionId }) return;
        settingsService.Settings.Window.HoverMotion = motionId;
        HoverMotionRegistry.Select(motionId);
        settingsService.Save();
        RenderLookLists();
    }

    private async void OnThemeChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string themeId }) return;
        if (string.Equals(themeId, settingsService.Settings.Window.Theme, StringComparison.OrdinalIgnoreCase)) return;
        await ToggleThemeAsync(themeId);
    }

    private void OnFontChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string fontName }) return;
        ApplyFont(fontName);
        settingsService.Save();
        RenderLookLists();
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
        if (currentPage is not null && !isPlayerPageVisible && !isLoginVisible)
            _ = ShowCatalogPageAsync(currentPage, animate: false);
    }

    private void OnQueueAutoscrollToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.IsQueueAutoscrollEnabled = QueueAutoscrollToggle.IsOn;
        settingsService.Save();
    }

    private void OnQueueAutoscrollResumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.QueueAutoscrollResumeSeconds = (int)Math.Round(QueueAutoscrollResumeSlider.Value);
        QueueAutoscrollResumeText.Text = settingsService.Settings.YoutubeMusic.QueueAutoscrollResumeSeconds + "s";
        settingsService.Save();
    }

    private void OnUiSoundVolumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.UiSoundVolume = Math.Clamp(e.NewValue, 0, 1);
        UiSoundPlayer.Volume = settingsService.Settings.YoutubeMusic.UiSoundVolume;
        settingsService.Save();
    }

    private void OnSettingsTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tab })
            ShowSettingsTab(tab);
    }

    private void ShowSettingsTab(string tab)
    {
        settingsTab = tab;
        settingsUi.ShowTab(tab,
            ("look", SettingsLookPanel),
            ("home", SettingsHomePanel),
            ("player", SettingsPlayerPanel),
            ("plugins", SettingsPluginsPanel),
            ("discord", SettingsDiscordPanel),
            ("developer", SettingsDeveloperPanel));
        SettingsLookTab.Opacity = tab == "look" ? 1 : 0.55;
        SettingsHomeTab.Opacity = tab == "home" ? 1 : 0.55;
        SettingsPlayerTab.Opacity = tab == "player" ? 1 : 0.55;
        SettingsPluginsTab.Opacity = tab == "plugins" ? 1 : 0.55;
        SettingsDiscordTab.Opacity = tab == "discord" ? 1 : 0.55;
        SettingsDeveloperTab.Opacity = tab == "developer" ? 1 : 0.55;
        DrawWaveBars();
    }

    private void OnGreetingLostFocus(object sender, RoutedEventArgs e)
    {
        settingsService.Settings.Home.GreetingTemplate = string.IsNullOrWhiteSpace(GreetingBox.Text) ? "haii {user} (´꒳`)" : GreetingBox.Text.Trim();
        settingsService.Save();
    }

    private void OnShowHomePlaylistsToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Home.ShowHomePlaylists = ShowHomePlaylistsToggle.IsOn;
        settingsService.Save();
    }

    private void OnAutoplaySettingsToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.IsAutoplayEnabled = AutoplaySettingsToggle.IsOn;
        settingsService.Save();
        UpdateAutoplayToggle();
    }

    private void OnYoutubeUnloadChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.YoutubePlayerUnloadMinutes = (int)Math.Round(YoutubeUnloadSlider.Value);
        YoutubeUnloadText.Text = settingsService.Settings.YoutubeMusic.YoutubePlayerUnloadMinutes + "m";
        settingsService.Save();
    }

    private void OnDiscordEnabledToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.DiscordRichPresence.IsEnabledByDefault = DiscordEnabledToggle.IsOn;
        discordService?.SetEnabled(DiscordEnabledToggle.IsOn);
        settingsService.Save();
        lastDiscordPresenceKey = "";
        _ = UpdateDiscordPresenceIfChangedAsync(lastNowPlaying);
    }

    private async Task UpdateDiscordPresenceIfChangedAsync(NowPlaying? nowPlaying)
    {
        if (discordService is null) return;
        var key = nowPlaying is null
            ? ""
            : string.Join("|", nowPlaying.VideoId, nowPlaying.Title, nowPlaying.IsPaused, nowPlaying.IsVideo, Math.Floor(nowPlaying.DurationSeconds));
        if (string.Equals(key, lastDiscordPresenceKey, StringComparison.Ordinal)) return;
        lastDiscordPresenceKey = key;
        await discordService.UpdatePresenceAsync(nowPlaying);
    }

    private void OnDiscordFieldsLostFocus(object sender, RoutedEventArgs e)
    {
        settingsService.Settings.DiscordRichPresence.WatchButtonText = DiscordWatchTextBox.Text;
        settingsService.Settings.DiscordRichPresence.ListenButtonText = DiscordListenTextBox.Text;
        settingsService.Settings.DiscordRichPresence.CustomButtonText = DiscordCustomTextBox.Text;
        settingsService.Settings.DiscordRichPresence.CustomButtonUrl = DiscordCustomUrlBox.Text;
        settingsService.Save();
    }

    private void OnDeveloperConsoleToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Developer.IsDeveloperConsoleEnabled = DeveloperConsoleToggle.IsOn;
        settingsService.Save();
    }

    private void OnPollIntervalChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.PollIntervalMs = (int)Math.Round(PollIntervalSlider.Value);
        PollIntervalText.Text = "Playback poll interval is " + settingsService.Settings.YoutubeMusic.PollIntervalMs + " ms.";
        UpdatePollInterval();
        settingsService.Save();
    }

    private void OnCacheStaleChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Developer.PageCacheStaleMinutes = (int)Math.Round(CacheStaleSlider.Value);
        CacheStaleText.Text = "Page cache goes stale after " + settingsService.Settings.Developer.PageCacheStaleMinutes + " minutes.";
        pageCacheService.SetStaleMinutes(settingsService.Settings.Developer.PageCacheStaleMinutes);
        settingsService.Save();
    }

    private void OnKeepAliveChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Developer.KeepAliveIntervalSeconds = (int)Math.Round(KeepAliveSlider.Value);
        KeepAliveText.Text = "Keep-alive runs every " + settingsService.Settings.Developer.KeepAliveIntervalSeconds + " seconds.";
        if (keepAliveTimer is not null)
            keepAliveTimer.Interval = TimeSpan.FromSeconds(settingsService.Settings.Developer.KeepAliveIntervalSeconds);
        settingsService.Save();
    }

    private void OnClearCacheClicked(object sender, RoutedEventArgs e)
    {
        pageCacheService.InvalidateAll();
    }

    private async Task OnTrackReorderRequested(CatalogTrack sourceTrack, CatalogTrack targetTrack, bool playerPage)
    {
        if (playerPage)
        {
            var from = IndexOfTrack(lastQueueTracks, sourceTrack);
            var to = IndexOfTrack(lastQueueTracks, targetTrack);
            if (from < 0 || to < 0 || from == to) return;
            var moved = lastQueueTracks[from];
            lastQueueTracks.RemoveAt(from);
            lastQueueTracks.Insert(to, moved);
            queueLocallyReordered = true;
            lastQueueSignature = "";
            if (!SwapQueueCubes(from, to))
                RenderQueue(lastQueueTracks.ToList());
            await YoutubeWebView.ExecuteScriptAsync($"typeof window.__leafMoveQueueItem === 'function' && window.__leafMoveQueueItem({from}, {to})");
            return;
        }

        if (currentPage is null) return;
        var playlistFrom = IndexOfTrack(currentPage.Tracks, sourceTrack);
        var playlistTo = IndexOfTrack(currentPage.Tracks, targetTrack);
        if (playlistFrom < 0 || playlistTo < 0 || playlistFrom == playlistTo) return;
        var playlistMoved = currentPage.Tracks[playlistFrom];
        currentPage.Tracks.RemoveAt(playlistFrom);
        currentPage.Tracks.Insert(playlistTo, playlistMoved);
        playlistLocallyReordered = true;
        RememberTrackOrder(currentPage);
        pageCacheService.Set(CacheKeyFor(currentSection, currentUrl), currentPage);
        if (playlistQueueOwned && !queueLocallyReordered && IsActivePlaylistPage())
        {
            lastQueueTracks.Clear();
            lastQueueTracks.AddRange(currentPage.Tracks.Select(track => WithActivePlaylistId(track)));
            lastQueueSignature = "";
            if (isPlayerPageVisible)
                RenderQueue(lastQueueTracks.ToList(), force: true);
        }
        if (!nativePageRenderer.SwapPlaylistTracks(NativePageContent, playlistFrom, playlistTo))
            await ShowCatalogPageAsync(currentPage, animate: false);
        await catalogScrapeService.MovePlaylistItemAsync(CatalogView, playlistFrom, playlistTo);
    }

    private bool SwapQueueCubes(int fromIndex, int toIndex)
    {
        if (QueueHost.Children.Count == 0 || QueueHost.Children[0] is not StackPanel grid) return false;
        var cubes = grid.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<Button>()).ToList();
        if (fromIndex < 0 || toIndex < 0 || fromIndex >= cubes.Count || toIndex >= cubes.Count) return false;
        var moved = cubes[fromIndex];
        cubes.RemoveAt(fromIndex);
        cubes.Insert(toIndex, moved);
        var rows = grid.Children.OfType<StackPanel>().ToList();
        foreach (var row in rows)
            row.Children.Clear();
        for (var index = 0; index < cubes.Count; index++)
        {
            var rowIndex = index / 2;
            if (rowIndex >= rows.Count) return false;
            rows[rowIndex].Children.Add(cubes[index]);
        }
        lastQueueSignature = string.Join("|", lastQueueTracks.Select(track => track.Href + track.Title));
        HighlightQueue();
        return true;
    }

    private void RememberTrackOrder(CatalogPage page)
    {
        localTrackOrders[CacheKeyFor(currentSection, currentUrl)] = page.Tracks.Select(track => track.Href ?? "").ToList();
    }

    private void ApplySavedTrackOrder(CatalogPage page)
    {
        if (!localTrackOrders.TryGetValue(CacheKeyFor(currentSection, currentUrl), out var hrefs) || hrefs.Count == 0)
            return;
        var localOrder = hrefs.Select(href => page.Tracks.FirstOrDefault(track => string.Equals(track.Href, href, StringComparison.OrdinalIgnoreCase)) ?? new CatalogTrack { Href = href }).ToList();
        ApplyLocalTrackOrder(page, localOrder);
        playlistLocallyReordered = true;
    }

    private double VideoCornerRadius() => ThemePluginService.VideoCornerRadius > 0 ? ThemePluginService.VideoCornerRadius : 28;

    private void ApplyVideoThemeCorners()
    {
        var radius = new CornerRadius(VideoCornerRadius());
        VideoFrame.CornerRadius = radius;
        PlayerPageArtBack.CornerRadius = radius;
        PlayerPageArtFront.CornerRadius = radius;
    }

    private void OnVideoModeToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture = VideoModeToggle.IsOn;
        settingsService.Save();
        injectionService.IsVideoModeWanted = VideoModeToggle.IsOn;
        _ = injectionService.SetVideoModeAsync(YoutubeWebView, VideoModeToggle.IsOn);
        UpdatePlayerModeToggle(animate: true);
        if (isPlayerPageVisible) ApplyPlayerSurfaceMode();
    }
    private void OnCardPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button) return;
        MotionHelper.HoverLift(button, true);
        Canvas.SetZIndex(button, 20);
        if (FindPlaylistStack(button) is Grid enteredStack)
            MotionHelper.OpenPlaylistStack(enteredStack, true);
        if (button.Tag is HomeShelfRenderer.HomeCardVisual visual)
            MotionHelper.SlideHoverCaption(visual.TitleOverlay, visual.FadeOverlay, true);
    }
    private void OnCardPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button) return;
        MotionHelper.HoverLift(button, false);
        Canvas.SetZIndex(button, 0);
        if (FindPlaylistStack(button) is Grid exitedStack)
            MotionHelper.OpenPlaylistStack(exitedStack, false);
        if (button.Tag is HomeShelfRenderer.HomeCardVisual visual)
            MotionHelper.SlideHoverCaption(visual.TitleOverlay, visual.FadeOverlay, false);
    }

    private void StartWaveMotion()
    {
        waveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
        waveTimer.Tick += (_, _) =>
        {
            waveBarRenderer.Phase += 0.11;
            settingsWavePhase += 0.035;
            DrawWaveBars();
        };
        waveTimer.Start();
        ProgressWaveCanvas.SizeChanged += (_, _) => DrawWaveBars();
        VolumeWaveCanvas.SizeChanged += (_, _) => DrawWaveBars();
    }

    private void TickBarMotion()
    {
        var moved = false;
        if (!playerBarController.IsSeeking)
            moved |= EaseSlider(ProgressSlider, progressTarget, 0.16);
        if (!playerBarController.IsVolumeDragging)
        {
            var volumeMoved = EaseSlider(VolumeSlider, volumeTarget, 0.22);
            if (volumeMoved)
            {
                playerBarController.IsSyncing = true;
                SettingsVolumeSlider.Value = VolumeSlider.Value;
                playerBarController.IsSyncing = false;
            }
            moved |= volumeMoved;
        }
        if (moved) DrawWaveBars();
    }

    private bool EaseSlider(Slider slider, double target, double factor)
    {
        var current = slider.Value;
        var delta = target - current;
        if (Math.Abs(delta) < 0.0007)
        {
            if (Math.Abs(delta) < 0.00001) return false;
            playerBarController.IsSyncing = true;
            slider.Value = target;
            playerBarController.IsSyncing = false;
            return true;
        }
        playerBarController.IsSyncing = true;
        slider.Value = current + delta * factor;
        playerBarController.IsSyncing = false;
        return true;
    }

    private void DrawWaveBars()
    {
        waveBarRenderer.Draw(ProgressWaveCanvas, ProgressWaveTrack, ProgressWaveFill, ProgressSlider.Value);
        waveBarRenderer.Draw(VolumeWaveCanvas, VolumeWaveTrack, VolumeWaveFill, VolumeSlider.Value);
        DrawSettingsWave(SettingsWaveTop, SettingsWaveTopPath, settingsWavePhase);
        DrawSettingsWave(SettingsWaveMid, SettingsWaveMidPath, settingsWavePhase + 0.8);
        DrawSettingsWave(SettingsWaveBottom, SettingsWaveBottomPath, settingsWavePhase + 1.6);
    }

    private static void DrawSettingsWave(Canvas canvas, Microsoft.UI.Xaml.Shapes.Path path, double phase)
    {
        var width = canvas.ActualWidth;
        if (width <= 0) return;
        var figure = new Microsoft.UI.Xaml.Media.PathFigure { StartPoint = new Point(0, 9) };
        var segment = new Microsoft.UI.Xaml.Media.PolyLineSegment();
        for (var x = 0d; x <= width; x += 10)
        {
            var diamond = ((int)(x / 10) % 2 == 0) ? 3.2 : -3.2;
            var y = 9 + diamond + Math.Sin((x / 28.0) + phase) * 1.4;
            segment.Points.Add(new Point(x, y));
        }
        figure.Segments.Add(segment);
        path.Data = new Microsoft.UI.Xaml.Media.PathGeometry { Figures = { figure } };
    }

    private void UpdateVideoCornerOverlay(double scale)
    {
        if (!ShouldShowWebViewSurface() || VideoFrame.Visibility != Visibility.Visible)
        {
            videoCornerOverlay.Hide();
            return;
        }
        try
        {
            var hwnd = WindowInterop.GetHwnd(this);
            var root = Content as UIElement ?? ContentHost;
            var point = VideoFrame.TransformToVisual(root).TransformPoint(new Point(0, 0));
            var fill = ((SolidColorBrush)GetThemeBrush("LeafBackgroundBrush")).Color;
            var border = ((SolidColorBrush)GetThemeBrush("LeafAccentBrush")).Color;
            videoCornerOverlay.Show(
                hwnd,
                (int)Math.Round(point.X * scale),
                (int)Math.Round(point.Y * scale),
                (int)Math.Round(VideoFrame.ActualWidth * scale),
                (int)Math.Round(VideoFrame.ActualHeight * scale),
                (int)Math.Round(VideoCornerRadius() * scale),
                fill,
                border);
        }
        catch
        {
            videoCornerOverlay.Hide();
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidPositionChange && !args.DidSizeChange) return;
        if (ShouldShowWebViewSurface())
        {
            SyncVideoSurfaceLayout();
            videoCornerOverlay.Raise();
        }
    }

    private void AttachRailMotion()
    {
        foreach (var button in new[] { HomeRailButton, ExploreRailButton, LibraryRailButton, AccountRailButton, SettingsRailButton })
        {
            button.PointerEntered += OnRailPointerEntered;
            button.PointerExited += OnRailPointerExited;
        }
    }

    private void OnRailPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button) MotionHelper.HoverLift(button, true);
    }

    private void OnRailPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button) MotionHelper.HoverLift(button, false);
    }

    private async Task OnMediaPlayPause()
    {
        if (songToResume is not null)
        {
            await ResumeSongAsync(songToResume);
            return;
        }
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.PlayPauseAsync();
        else if (playerService is not null)
            await playerService.PlayPauseAsync();
        if (lastNowPlaying is null) return;
        lastNowPlaying.IsPaused = !lastNowPlaying.IsPaused;
        lastDiscordPresenceKey = "";
        await UpdateDiscordPresenceIfChangedAsync(lastNowPlaying);
    }

    private async Task OnMediaNext()
    {
        if ((!youtubePlayerActive || queueLocallyReordered || playlistQueueOwned) && await PlayNextTrackAsync()) return;
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.NextAsync();
        else if (playerService is not null)
            await playerService.NextAsync();
    }

    private async Task OnMediaPrevious()
    {
        if ((lastNowPlaying?.PositionSeconds ?? 0) > 3)
        {
            if (songToResume is not null) songToResume.PositionSeconds = 0;
            if (youtubePlayerActive && youtubeWatchPlayer is not null)
                await youtubeWatchPlayer.SeekToFractionAsync(0);
            else if (playerService is not null)
                await playerService.SeekToSecondsAsync(0);
            return;
        }
        if ((!youtubePlayerActive || queueLocallyReordered || playlistQueueOwned) && await PlayAdjacentNativeAsync(-1)) return;
        if (youtubePlayerActive && youtubeWatchPlayer is not null)
            await youtubeWatchPlayer.PreviousAsync();
        else if (playerService is not null)
            await playerService.PreviousAsync();
    }

    private void ApplyDefaultPlayerArt()
    {
        var coverPath = Path.Combine(AppContext.BaseDirectory, "Assets", "default_cover.jpg");
        miniCoverController.ApplyDefault(PlayerArtFront, PlayerArtBack, coverPath);
        playerCoverController.ApplyDefault(PlayerPageArtFront, PlayerPageArtBack, coverPath);
    }

    private static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) seconds = 0;
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    private IntPtr SubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (mediaControlsService?.HandleWindowMessage(msg, wParam) == true)
            return IntPtr.Zero;
        if (trayService?.HandleWindowMessage(msg, lParam) == true)
            return IntPtr.Zero;
        var result = DefSubclassProc(hWnd, msg, wParam, lParam);
        if (msg is WmMove or WmMoving or WmSize or WmWindowPosChanged or WmExitSizeMove)
        {
            if (ShouldShowWebViewSurface())
            {
                if (msg is WmSize)
                    SyncVideoSurfaceLayout();
                videoCornerOverlay.Raise();
            }
        }
        return result;
    }

    private delegate IntPtr SubclassProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr uIdSubclass, IntPtr dwRefData);
    private SubclassProcDelegate? subclassProcKeepAlive;

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProcDelegate pfnSubclass, IntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static Grid? FindPlaylistStack(Button button)
    {
        if (button.Content is Grid stack) return stack;
        if (button.Content is Panel panel)
        {
            foreach (var child in panel.Children)
            {
                if (child is Grid childStack) return childStack;
            }
        }
        return null;
    }

    private void KeepSubclassAlive()
    {
        subclassProcKeepAlive = SubclassProc;
        SetWindowSubclass(WindowInterop.GetHwnd(this), subclassProcKeepAlive, subclassId, IntPtr.Zero);
    }

    private const uint WmMove = 0x0003;
    private const uint WmSize = 0x0005;
    private const uint WmMoving = 0x0216;
    private const uint WmExitSizeMove = 0x0232;
    private const uint WmWindowPosChanged = 0x0047;

    private enum WebViewHostMode
    {
        Hidden,
        Login,
        Video,
    }
}
