using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Windows.Foundation;
using Windows.Graphics;

namespace leaftube;

public sealed partial class MainWindow : Window
{
    private readonly SettingsService settingsService = App.SettingsService;
    private readonly WebViewInjectionService injectionService = new();
    private readonly AccountActionService accountActions;
    private readonly PageCacheService pageCacheService = new();
    private readonly InnerTubeClient innerTubeClient = new();
    private readonly InnerTubeCatalogService innerTubeCatalog;
    private readonly NativePageRenderer nativePageRenderer = new();
    private readonly CoverArtController miniCoverController = new();
    private readonly CoverArtController playerCoverController = new();
    private readonly WebViewSessionService webViewSessionService = App.WebViewSession;
    private YoutubePlayerService? playerService;
    private SongLoader? songLoader;
    private CoreWebView2Environment? webViewEnvironment;
    private readonly VideoSurfaceController videoSurfaceController = new();
    private readonly TrackReorderController trackReorderController = new();
    private AccountInfo account = AccountInfo.None;
    private bool isAccountRequested;
    private readonly SavedLibrary savedLibrary = new(AppFolder.PathOf("library.json"));
    private string loadingUrl = "";
    private bool isQueueShuffled;
    private bool isAccountPageReloading;
    private bool playlistLocallyReordered;
    // Moves are sent one after the other, because each one counts on the order the last one left.
    private Task playlistMoves = Task.CompletedTask;
    private readonly Dictionary<string, List<string>> localTrackOrders = new(StringComparer.OrdinalIgnoreCase);
    private string settingsReturnSection = PageKind.Home;
    private string settingsReturnUrl = MusicUrl.Home;
    private LoginWindow? loginWindow;
    private readonly PlayerBarController playerBarController = new();
    private DiscordService? discordService;
    private readonly PluginHost pluginHost = new();
    private TrayService? trayService;
    private UI.TrayMenuWindow? trayMenu;
    private MediaControlsService? mediaControlsService;
    private readonly PlaybackClock playbackClock = new();
    private readonly DispatcherTimer positionTimer = new();
    private readonly DispatcherTimer resyncTimer = new();
    private readonly DispatcherTimer motionTimer = new();
    private const int MinKeepAliveSeconds = 10;
    private DispatcherTimer? keepAliveTimer;
    private DispatcherTimer? webViewHideTimer;
    private string lastDiscordPresenceKey = "";
    private DispatcherTimer? videoLayoutTimer;
    private readonly WaveBarRenderer waveBarRenderer = new();
    private readonly VideoCornerOverlay videoCornerOverlay = new();
    private double settingsWavePhase;
    private bool isWebViewReady;
    private bool isLoginVisible;
    private bool isPlayerPageVisible;
    private bool isThemeRevealAnimating;
    private string currentSection = PageKind.Home;
    private string currentUrl = MusicUrl.Home;
    private string libraryTab = PageTab.Playlists;
    private string searchTab = PageTab.All;
    private string profileTab = PageTab.All;
    private string playerReturnSection = PageKind.Home;
    private string playerReturnUrl = MusicUrl.Home;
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
    // The longest the droplet stays closed while a song or video loads.
    private const int PlayerSceneTimeoutMs = 400;
    // The queue and the cover may take this much longer than the video.
    private const int PlayerDetailsTimeoutMs = 800;
    private const int ScenePollMs = 40;
    // About as many as fit on the page.
    private const int VisibleQueueCubes = 14;
    private const int VideoFitAttempts = 12;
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
    private const int LoadMoreSongsBeforeEnd = 10;
    private const double LoadMoreBeforePageEnd = 900;
    private readonly Dictionary<string, Task> partLoads = [];
    private string queueNextToken = "";
    private bool queueLocallyReordered;
    private bool playlistQueueOwned;
    private string activePlaylistId = "";
    // The page of the playlist or album that the queue comes from, for friends who join from Discord.
    private string queuePageUrl = "";
    private long lastDiscordStart;
    private string? leafUrlForStart;
    private int joinGeneration;
    private string activePlaylistKey = "";
    private int playerSceneGeneration;
    private Task songStart = Task.CompletedTask;
    private bool isVideoStillShown;
    private const int VideoStillTimeoutMs = 300;
    private AcrylicBackdrop? acrylicBackdrop;
    private readonly UpdateService updateService = new();
    private readonly ThemeFileWatcher themeFileWatcher;
    private readonly ThemePicker themePicker;
    private readonly SmoothScroll pageScroll;
    private const int OldPageFreeDelayMs = 2000;
    private bool isPlayerVideoShown;
    // The video on the player page, or its frame while the next one loads. Otherwise the cover is shown.
    private string shownPlayerVideoId = "";
    private bool isFadingInPlayerVideo;
    private bool isResizingPlayerVideo;
    private bool isSwappingPlayerVideo;
    private Task playerVideoFadeOut = Task.CompletedTask;
    // YouTube sometimes holds a video back for seconds. The cover is shown then, instead of an empty frame.
    private const int NextVideoAttempts = 40;
    private const int NextVideoPollMs = 40;
    // A song that plays this many polls without a picture has none.
    private const int NoPictureAttempts = 10;
    private bool isQueueAutoScrolling;
    private DateTime lastUserQueueScrollUtc = DateTime.MinValue;
    private DateTime lastAutoscrollUtc = DateTime.MinValue;
    private string lastAutoscrollVideoId = "";

    public MainWindow()
    {
        innerTubeCatalog = new InnerTubeCatalogService(innerTubeClient);
        accountActions = new AccountActionService(innerTubeClient);
        playlistService = new PlaylistService(innerTubeClient);
        playlistSongs = new PlaylistSongs(innerTubeCatalog, savedLibrary);
        innerTubeClient.Session = savedLibrary.LastSession;
        SliderHandles.Select(settingsService.Settings.Window.SliderHandle);
        taskbarPlayer = new TaskbarPlayerPlugin(settingsService.Settings.Window.IsTaskbarPlayerEnabled, CreateTaskbarPlayerWindow);
        InitializeComponent();
        VersionText.Text = "leaftube v" + updateService.CurrentVersion;
        themeFileWatcher = new ThemeFileWatcher(DispatcherQueue, OnThemeFileSaved);
        themePicker = new ThemePicker(ThemeButton, CreateThemeCircle);
        pageScroll = new SmoothScroll(NativePageScrollViewer);
        pageScroll.TakeWheel(NativePageContent);
        queueScroll = new SmoothScroll(QueueScrollViewer);
        queueScroll.TakeWheel(QueueHost);
        settingsScroll = new SmoothScroll(SettingsScrollViewer);
        settingsScroll.TakeWheel(SettingsContent);
        Title = "leaftube";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarHost);
        WindowChromeHelper.RemoveTopGap(this);
        HoverMotionRegistry.Reload();
        HoverMotionRegistry.Select(settingsService.Settings.Window.HoverMotion);
        HoverMotionRegistry.CustomDurationMs = settingsService.Settings.Window.HoverDurationMs;
        ApplyTheme(settingsService.Settings.Window.Theme);
        ApplyFont(settingsService.Settings.Window.FontFamily);
        ApplyDefaultPlayerArt();
        StartWaveMotion();
        AttachRailMotion();
        UpdateRailIcons();

        var appWindow = WindowInterop.GetAppWindow(this);
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath)) appWindow.SetIcon(iconPath);
        ApplyWindowSize(appWindow);
        appWindow.Changed += OnAppWindowChanged;
        appWindow.Closing += OnAppWindowClosing;

        anythingPressedHandler = OnAnythingPressed;
        RootGrid.AddHandler(UIElement.PointerPressedEvent, anythingPressedHandler, true);
        Activated += OnActivated;
        Closed += OnClosed;
        YoutubeWebView.Loaded += OnWebViewLoaded;
        ContentHost.SizeChanged += OnVideoAreaSizeChanged;
        VideoFrame.SizeChanged += OnVideoAreaSizeChanged;
        PlayerStage.SizeChanged += OnVideoAreaSizeChanged;
        PlayerPageHost.SizeChanged += OnVideoAreaSizeChanged;
        QueueScrollViewer.ViewChanged += OnQueueScrollViewerViewChanged;
        queueWheelHandler = OnQueueScrollViewerPointerWheelChanged;
        QueueScrollViewer.AddHandler(UIElement.PointerWheelChangedEvent, queueWheelHandler, true);
        trackReorderController.Attach(NativePageScrollViewer);
        NativePageScrollViewer.ViewChanged += OnPageViewChanged;
        NativePageContent.ContextRequested += OnCardContextRequested;
        QueueHost.ContextRequested += OnCardContextRequested;
        CardFlyout.OpenChanged += OnCardOpenChanged;
        trackReorderController.Attach(QueueScrollViewer);
        trackReorderController.PreviewHost = DragPreviewLayer;
        trackReorderController.GetBrush = GetThemeBrush;
        trackReorderController.IsPlayerPageVisible = IsPlayerPageOpen;
        trackReorderController.FindRoot = FindReorderRoot;
        trackReorderController.SetScrollEnabled = SetPageScrollEnabled;
        trackReorderController.ReorderRequested += OnTrackReorderRequested;
    }

    private bool IsPlayerPageOpen() => isPlayerPageVisible;

    private UIElement FindReorderRoot() => isPlayerPageVisible ? QueueHost : NativePageContent;

    private void SetPageScrollEnabled(bool isEnabled)
    {
        QueueScrollViewer.VerticalScrollMode = isEnabled ? ScrollMode.Enabled : ScrollMode.Disabled;
        NativePageScrollViewer.VerticalScrollMode = isEnabled ? ScrollMode.Enabled : ScrollMode.Disabled;
    }

    private void OnVideoAreaSizeChanged(object sender, SizeChangedEventArgs e) => SyncVideoSurfaceLayout();

    private void OnPageViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => LoadMoreNearPageEnd();

    public void HandleLeafUrl(string leafUrl)
    {
        if (!isWebViewReady)
        {
            // The app was started by this link and cannot play yet.
            leafUrlForStart = leafUrl;
            return;
        }
        var parsed = DeepLinkHelper.ParseLeafProtocolUrl(leafUrl);
        if (parsed is null) return;
        ShowFromTray();
        if (YoutubeUrlHelper.IsWatchUrl(parsed.TargetUrl))
        {
            _ = JoinSongAsync(parsed);
            return;
        }
        _ = OpenNativePageAsync(YoutubeUrlHelper.SectionForUrl(parsed.TargetUrl), parsed.TargetUrl, pushHistory: true);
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
        mediaControlsService?.EnsureThumbnailButtons();
        UpdateMotion();
        if (ShouldShowWebViewSurface())
            SyncVideoSurfaceLayout();
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
        ShowLastPlayedSong();
        var userDataFolder = AppFolder.PathOf("WebView2");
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

        injectionService.IsVideoSurfaceEnabled = false;
        injectionService.IsVideoModeWanted = settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        await injectionService.InstallAsync(YoutubeWebView, settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture);
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
        core.WebMessageReceived += OnWebMessageReceived;
        core.ScriptDialogOpening += OnScriptDialogOpening;
        core.NewWindowRequested += OnNewWindowRequested;
        core.Navigate(settingsService.Settings.YoutubeMusic.Url);

        playerService = new YoutubePlayerService(YoutubeWebView);
        songLoader = new SongLoader(YoutubeWebView, playerService);
        innerTubeClient.Browser = core;
        pageCacheService.SetStaleMinutes(settingsService.Settings.Developer.PageCacheStaleMinutes);
        playerService.RememberVolume(settingsService.Settings.YoutubeMusic.VolumeLevel, settingsService.Settings.YoutubeMusic.IsMuted);
        await playerService.SetVolumeAsync(settingsService.Settings.YoutubeMusic.VolumeLevel);
        await playerService.SetMutedAsync(settingsService.Settings.YoutubeMusic.IsMuted);
        await pluginHost.LoadAsync([new DiscordPlugin(settingsService.Settings.DiscordRichPresence), taskbarPlayer], YoutubeWebView);
        discordService = (pluginHost.Find("discord") as DiscordPlugin)?.Service;
        RenderPluginList();

        trayService = new TrayService(this, ShowFromTray, ShowTrayMenu);
        trayService.Create();

        mediaControlsService = new MediaControlsService(this, OnMediaPlayPause, OnMediaNext, OnMediaPrevious);
        mediaControlsService.Initialize();
        KeepSubclassAlive();

        playerBarController.IsSyncing = true;
        VolumeSlider.Value = settingsService.Settings.YoutubeMusic.VolumeLevel;
        SettingsVolumeSlider.Value = settingsService.Settings.YoutubeMusic.VolumeLevel;
        VideoModeToggle.IsOn = settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture;
        QueueAutoscrollToggle.IsOn = settingsService.Settings.YoutubeMusic.IsQueueAutoscrollEnabled;
        QueueAutoscrollResumeSlider.Value = Math.Clamp(settingsService.Settings.YoutubeMusic.QueueAutoscrollResumeSeconds, 5, 120);
        QueueAutoscrollResumeText.Text = ((int)QueueAutoscrollResumeSlider.Value) + "s";
        AutoplaySettingsToggle.IsOn = settingsService.Settings.YoutubeMusic.IsAutoplayEnabled;
        ShowRepeatMode();
        ShowPreferredQuality();
        GreetingBox.Text = settingsService.Settings.Home.GreetingTemplate;
        EmptyTextBox.Text = settingsService.Settings.Home.EmptyText;
        ErrorTextBox.Text = settingsService.Settings.Home.ErrorText;
        ShowHomePlaylistsToggle.IsOn = settingsService.Settings.Home.ShowHomePlaylists;
        ShowRecommendationsToggle.IsOn = innerTubeCatalog.IsHomeShown = settingsService.Settings.Home.ShowRecommendations;
        OwnPictureToggle.IsOn = settingsService.Settings.Home.IsOwnPictureShown;
        HomePictureOpacitySlider.Value = Math.Round(settingsService.Settings.Home.PictureOpacity * 100);
        ChannelPictureOpacitySlider.Value = Math.Round(settingsService.Settings.Home.ChannelPictureOpacity * 100);
        HomePictureText.Text = HomePictureHint;
        ShowPictureOpacity();
        ShowDiscordTab(settingsService.Settings.DiscordRichPresence.IsEnabledByDefault);
        DiscordWatchTextBox.Text = settingsService.Settings.DiscordRichPresence.WatchButtonText;
        DiscordListenTextBox.Text = settingsService.Settings.DiscordRichPresence.ListenButtonText;
        DiscordCustomTextBox.Text = settingsService.Settings.DiscordRichPresence.CustomButtonText;
        DiscordCustomUrlBox.Text = settingsService.Settings.DiscordRichPresence.CustomButtonUrl;
        DeveloperConsoleToggle.IsOn = settingsService.Settings.Developer.IsDeveloperConsoleEnabled;
        ResyncSlider.Value = settingsService.Settings.Playback.ResyncSeconds;
        SongSaveSlider.Value = settingsService.Settings.Playback.SongSaveIntervalSeconds;
        ShowPlaybackSettingTexts();
        CacheStaleSlider.Value = settingsService.Settings.Developer.PageCacheStaleMinutes;
        KeepAliveSlider.Value = Math.Clamp(settingsService.Settings.Developer.KeepAliveIntervalSeconds, MinKeepAliveSeconds, 60);
        ShowDeveloperSettingTexts();
        HoverDurationSlider.ThumbToolTipValueConverter = SliderText.HoverTime;
        HomePictureOpacitySlider.ThumbToolTipValueConverter = ChannelPictureOpacitySlider.ThumbToolTipValueConverter = SliderText.Percent;
        WaveSpeedSlider.ThumbToolTipValueConverter = WaveHeightSlider.ThumbToolTipValueConverter = WaveCountSlider.ThumbToolTipValueConverter = SliderText.Percent;
        SettingsVolumeSlider.ThumbToolTipValueConverter = SliderText.PercentOfOne;
        CacheStaleSlider.ThumbToolTipValueConverter = SliderText.Minutes;
        foreach (var slider in new[] { QueueAutoscrollResumeSlider, SongSaveSlider, ResyncSlider, KeepAliveSlider })
            slider.ThumbToolTipValueConverter = SliderText.Seconds;
        HoverDurationSlider.Value = settingsService.Settings.Window.HoverDurationMs / 1000.0;
        ShowHoverDuration();
        WaveSpeedSlider.Value = settingsService.Settings.Animation.WaveSpeedPercent;
        WaveHeightSlider.Value = settingsService.Settings.Animation.WaveHeightPercent;
        WaveCountSlider.Value = settingsService.Settings.Animation.WaveCountPercent;
        ApplyWaveLook();
        ShowSettingsTab("look");
        RenderLookLists();
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
        UpdatePlayerModeToggle(animate: false);
        UpdateAutoplayToggle();
        playerBarController.IsSyncing = false;

        StartTimers();
        isWebViewReady = true;
        await RefreshAccountAsync();
        await OpenNativePageAsync(PageKind.Home, MusicUrl.Home, pushHistory: false);
        if (leafUrlForStart is { } leafUrl)
        {
            leafUrlForStart = null;
            HandleLeafUrl(leafUrl);
        }
        }
        catch (Exception ex)
        {
            ErrorLog.Write("init", ex);
        }
    }

    private void StartTimers()
    {
        ApplyResyncInterval();
        resyncTimer.Tick += OnResyncTick;
        resyncTimer.Start();

        keepAliveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(MinKeepAliveSeconds, settingsService.Settings.Developer.KeepAliveIntervalSeconds)) };
        keepAliveTimer.Tick += OnKeepAliveTick;
        keepAliveTimer.Start();

        webViewHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        webViewHideTimer.Tick += OnWebViewHideTick;
        webViewHideTimer.Start();

        videoLayoutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        videoLayoutTimer.Tick += OnVideoLayoutTick;
        videoLayoutTimer.Start();
    }

    private async void OnResyncTick(object? sender, object e)
    {
        await SyncPlaybackAsync();
        await RefreshAccountAsync();
    }

    private async void OnKeepAliveTick(object? sender, object e)
    {
        if (playerService is not null) await playerService.KeepAliveAsync();
    }

    private void OnWebViewHideTick(object? sender, object e)
    {
        if (!ShouldShowWebViewSurface())
        {
            ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
            videoCornerOverlay.Hide();
        }
        else
            ShowVideoWindows();
    }

    private void OnVideoLayoutTick(object? sender, object e)
    {
        if (!ShouldShowWebViewSurface()) return;
        ShowVideoWindows();
        if (!isPreparingPlayerSurface)
            _ = YoutubeWebView.ExecuteScriptAsync("typeof window.__leafPinVideoSurface === 'function' && window.__leafPinVideoSurface()");
    }

    private void ApplyResyncInterval() =>
        resyncTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, settingsService.Settings.Playback.ResyncSeconds));

    private async void OnWebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (args.WebMessageAsJson == JsonSerializer.Serialize(YoutubePlayerService.PlaybackChangedMessage))
            await SyncPlaybackAsync();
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
            await playerService.SetQualityAsync(settingsService.Settings.YoutubeMusic.PreferredQuality);
        }
        await pluginHost.ApplyPageAsync();
        isAccountPageReloading = false;
        if (account.Name.Length == 0) isAccountRequested = false;
        await RefreshAccountAsync();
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

    // Reads the player after one of its events, and now and then in case an event was missed.
    private async Task SyncPlaybackAsync()
    {
        if (!isWebViewReady || playerService is null) return;
        var nowPlaying = await ReadNowPlayingAsync();
        if (nowPlaying is null) return;
        if (await ContinueAfterSongEndAsync(nowPlaying)) return;
        if (!playerBarController.IsVolumeDragging && nowPlaying.VolumeLevel is double currentVolume && Math.Abs(currentVolume - playerService.LastVolumeLevel) > 0.02)
            await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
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
        RefreshPlaylistIcon();
        UpdatePlayerUi(nowPlaying);
        await UpdateDiscordPresenceIfChangedAsync(nowPlaying);
        if (mediaControlsService is not null) await mediaControlsService.UpdateAsync(nowPlaying);
        if (isPlayerPageVisible && !isPlayerRevealAnimating) await SyncPlayerPageAsync(nowPlaying);
        UpdatePositionTimer();
        await pluginHost.NotifyNativeEventAsync("now-playing", JsonSerializer.Serialize(nowPlaying));
    }

    private async Task SyncPlayerPageAsync(NowPlaying nowPlaying)
    {
        var videoId = nowPlaying.VideoId ?? "";
        if (NeedsVideoSwap())
            _ = SwapPlayerVideoAsync();
        else if (IsPlayerSurfaceOutdated() && !isPreparingPlayerSurface && !isSwappingPlayerVideo)
            ApplyPlayerSurfaceMode();
        UpdatePlayerModeToggle(animate: lastToggleShowsVideo != ToggleShowsVideo());
        if (videoId != lastQueueVideoId)
        {
            queueRefreshAttempts = 0;
            await RefreshQueueAsync();
        }
        else if (IsQueueMissing())
        {
            if (queueLoadingVideoId.Length > 0) return;
            queueRefreshAttempts++;
            await RefreshQueueAsync();
        }
        else
        {
            HighlightQueue();
            MaybeAutoscrollQueue();
        }
    }

    // Until the new song has started, the web page still shows the video of the song before.
    private bool IsPlayerSurfaceOutdated() => songStart.IsCompleted
        && (lastAppliedVideoSurface != IsVideoSurfaceActive() || (IsVideoSurfaceActive() && !isVideoSurfaceReady));

    private bool IsQueueMissing() => lastQueueCount <= 1 && queueRefreshAttempts < MaxQueueRetries;

    private bool IsPlayerPageUnfinished() => isPlayerPageVisible
        && ((lastNowPlaying?.VideoId ?? "") != lastQueueVideoId || IsPlayerSurfaceOutdated() || IsQueueMissing());

    // Changes the shown time each second. Stops while nothing plays.
    private async Task TickPositionAsync()
    {
        ShowPosition();
        if (lastNowPlaying is not null) lastNowPlaying.PositionSeconds = playbackClock.PositionSeconds;
        lastPlayedStore.TrackEvery(TimeSpan.FromSeconds(settingsService.Settings.Playback.SongSaveIntervalSeconds), lastNowPlaying);
        if (isPlayerPageVisible) MaybeAutoscrollQueue();
        UpdatePositionTimer();
        if (playbackClock.HasReachedEnd || IsPlayerPageUnfinished()) await SyncPlaybackAsync();
    }

    private void UpdatePositionTimer()
    {
        positionTimer.Stop();
        if (!playbackClock.IsRunning && !IsPlayerPageUnfinished()) return;
        positionTimer.Interval = playbackClock.UntilNext(TimeSpan.FromMilliseconds(Math.Max(1, settingsService.Settings.Playback.PositionRefreshMs)));
        positionTimer.Start();
    }

    private void ShowPosition()
    {
        if (!playerBarController.IsSeeking) SetSlider(ProgressSlider, playbackClock.Fraction);
        PositionText.Text = FormatTime(ProgressSlider.Value * playbackClock.DurationSeconds);
    }

    private void SetSlider(Slider slider, double value)
    {
        playerBarController.IsSyncing = true;
        slider.Value = value;
        playerBarController.IsSyncing = false;
    }

    private async Task<NowPlaying?> ReadNowPlayingAsync()
    {
        if (songToResume is not null) return songToResume;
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
        var href = MusicUrl.Watch + song.VideoId;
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
        ShowArtists();
        PlayPauseIcon.Icon = nowPlaying.IsPaused ? "play" : "pause";
        LikeIcon.Opacity = 1;
        LikeIcon.BrushKey = SwitchBrushKey(IsSongLiked(nowPlaying));
        ShowSongSaved();
        MuteIcon.Icon = nowPlaying.IsMuted == true || playerService?.LastMuted == true ? "unmute" : "mute";
        playbackClock.Set(nowPlaying.PositionSeconds, nowPlaying.DurationSeconds, isRunning: !nowPlaying.IsPaused && !nowPlaying.IsWaiting);
        DurationText.Text = FormatTime(nowPlaying.DurationSeconds);
        ShowPosition();
        ShowTaskbarPlayer(nowPlaying);
        if (!playerBarController.IsVolumeDragging && !taskbarPlayer.IsVolumeDragging && playerService is not null)
        {
            SetSlider(VolumeSlider, playerService.LastVolumeLevel);
            SetSlider(SettingsVolumeSlider, playerService.LastVolumeLevel);
        }
        DrawWaveBars();
        UpdatePositionTimer();
        UpdateMotion();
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
        if (pushHistory && !forceRefresh && IsPageOpen(section, YoutubeUrlHelper.CanonicalizeHref(url)))
        {
            pageScroll.GlideTo(0);
            return;
        }
        var generation = ++pageLoadGeneration;
        loadingUrl = "";
        if (pushHistory && !string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase))
            history.Push(new NativeRoute { Section = currentSection, Url = currentUrl });

        foreach (var token in partLoads.Where(load => load.Value.IsCompleted).Select(load => load.Key).ToList())
            partLoads.Remove(token);
        currentSection = section;
        UpdateRailIcons();
        url = YoutubeUrlHelper.CanonicalizeHref(url);
        if (!string.Equals(currentUrl, url, StringComparison.OrdinalIgnoreCase))
        {
            playlistLocallyReordered = false;
            if (IsPlaylistOrAlbumUrl(section, url))
                queueLocallyReordered = false;
        }
        currentUrl = url;
        if (string.Equals(section, PageKind.Search, StringComparison.OrdinalIgnoreCase) && pushHistory)
            searchTab = PageTab.All;
        isPlayerPageVisible = false;
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        isPlayerVideoShown = false;
        isLoginVisible = false;
        LoginChrome.Visibility = Visibility.Collapsed;
        PageHost.IsHitTestVisible = true;
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Visible;
        HideSettings();
        PageHost.Visibility = Visibility.Visible;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        await pluginHost.NotifyNativeEventAsync("page-open", JsonSerializer.Serialize(new { section, url }));
        if (generation != pageLoadGeneration) return;

        var cacheKey = CacheKeyFor(section, url);
        if (!forceRefresh && pageCacheService.TryGet(cacheKey, out var cachedPage, out var isStale) && HasContent(cachedPage) && CachedPageMatchesRequest(cachedPage, url) && HasPlayableCards(cachedPage))
        {
            await ShowCatalogPageAsync(cachedPage, animate: true);
            if (!playlistLocallyReordered && !localTrackOrders.ContainsKey(cacheKey) && isStale)
                _ = RefreshPageInBackgroundAsync(url, cacheKey);
            return;
        }
        if (pageCacheService.TryGet(cacheKey, out cachedPage, out _) && (!CachedPageMatchesRequest(cachedPage, url) || !HasPlayableCards(cachedPage)))
            pageCacheService.Invalidate(cacheKey);

        loadingUrl = url;
        await ShowSkeletonAsync();
        try
        {
            var page = await innerTubeCatalog.LoadPageAsync(url, searchTab, isNewRequest: forceRefresh);
            page.RequestedHref = url;
            if (HasContent(page)) pageCacheService.Set(cacheKey, page);
            UpdateInnerTubeDump();
            // The user opened another page while this one was loading.
            if (generation != pageLoadGeneration) return;
            if (!HasContent(page))
            {
                if (CanBeEmpty(page))
                {
                    pageCacheService.Invalidate(cacheKey);
                    await ShowCatalogPageAsync(page, animate: true);
                }
                else if (pageCacheService.TryGet(cacheKey, out var fallback, out _) && HasContent(fallback) && CachedPageMatchesRequest(fallback, url))
                    await ShowCatalogPageAsync(fallback, animate: true);
                else
                    ShowFailure(null);
                return;
            }
            await ShowCatalogPageAsync(page, animate: !isPlayerPageVisible && !isPlayerRevealAnimating);
        }
        catch (Exception exception)
        {
            ErrorLog.Write("page " + url, exception);
            if (generation == pageLoadGeneration) ShowFailure(exception);
        }
        finally
        {
            if (generation == pageLoadGeneration) loadingUrl = "";
            if (!ShouldShowWebViewSurface())
                SetWebViewHostMode(WebViewHostMode.Hidden);
        }
    }

    // True when a click on this page would only load and draw the same again. A search can still change its tab.
    private bool IsPageOpen(string section, string url)
    {
        if (section == PageKind.Search || section != currentSection || !string.Equals(url, currentUrl, StringComparison.OrdinalIgnoreCase)) return false;
        if (isPlayerPageVisible || isLoginVisible || SettingsOverlay.Visibility == Visibility.Visible) return false;
        if (loadingUrl == url) return true;
        // Another saved copy is a newer one.
        return currentPage is not null && pageCacheService.TryGet(CacheKeyFor(section, url), out var saved, out _) && ReferenceEquals(saved, currentPage);
    }

    private async Task RefreshPageInBackgroundAsync(string url, string cacheKey)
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
        if (!HasContent(page) || !CachedPageMatchesRequest(page, url)) return;
        page.RequestedHref = url;
        pageCacheService.Set(cacheKey, page);
        if (generation != pageLoadGeneration || isPlayerPageVisible || isLoginVisible) return;
        if (!CatalogPageContentMatches(currentPage, page))
        {
            // YouTube mixes these two anew for every request. The new mix waits until the page is opened the next time.
            if (currentSection is PageKind.Home or PageKind.Explore) return;
            await RedrawPageAsync(page);
        }
        // The saved page can be days old, and YouTube may no longer accept its key for the next part.
        else if (currentPage is not null && currentPage.Tracks.Count == page.Tracks.Count && currentPage.Uploads.Count == page.Uploads.Count && currentPage.Shelves.Sum(shelf => shelf.Cards.Count) == page.Shelves.Sum(shelf => shelf.Cards.Count))
        {
            currentPage.NextToken = page.NextToken;
            pageCacheService.Set(cacheKey, currentPage);
        }
    }

    // Draws the open page again, or a newer copy of it, at the same place in the list.
    private async Task RedrawPageAsync(CatalogPage? newer = null)
    {
        if (isPlayerPageVisible || isLoginVisible || SettingsOverlay.Visibility == Visibility.Visible) return;
        // What was changed in the app is in the saved copy.
        var saved = pageCacheService.TryGet(CacheKeyFor(currentSection, currentUrl), out var copy, out _) ? copy : currentPage;
        if ((newer ?? saved) is not { } page) return;
        var offset = NativePageScrollViewer.VerticalOffset;
        await ShowCatalogPageAsync(page, animate: false);
        if (!ReferenceEquals(currentPage, page)) return;
        NativePageScrollViewer.UpdateLayout();
        pageScroll.JumpTo(offset);
    }

    private async Task ShowSkeletonAsync()
    {
        PageStatusText.Visibility = Visibility.Collapsed;
        nativePageRenderer.RenderSkeleton(NativePageContent, GetThemeBrush);
        await Task.Yield();
    }

    // The library, a search or a playlist with a name can really have nothing in it. Any other empty page is a mistake.
    private static bool CanBeEmpty(CatalogPage page) =>
        page.Kind is PageKind.Library or PageKind.Search || (page.Kind == PageKind.Detail && page.Title is not ("" or PageKind.Detail));

    // Without an exception YouTube did answer, but the app found nothing in the answer.
    private void ShowFailure(Exception? exception)
    {
        currentPage = null;
        nativePageRenderer.RenderFailure(
            NativePageContent,
            currentSection,
            libraryTab,
            searchTab,
            GetThemeBrush,
            OnLibraryTabClicked,
            OnSearchTabClicked,
            settingsService.Settings.Home.ErrorText,
            CreateFailureReport(exception),
            RetryPage,
            CopyText);
        pageScroll.JumpTo(0);
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
    }

    private string CreateFailureReport(Exception? exception)
    {
        var refused = exception as CatalogRequestException;
        var request = refused?.Request ?? (exception is null ? innerTubeClient.LastEndpoint + " " + innerTubeClient.LastRequestId : "no answer");
        var response = refused?.Response ?? (exception is null ? innerTubeClient.LastJsonPreview : "none");
        return string.Join("\n",
            "leaftube " + updateService.CurrentVersion + ", windows " + Environment.OSVersion.Version,
            "time: " + DateTime.UtcNow.ToString("u"),
            "page: " + currentUrl,
            "request: " + request,
            "",
            "error: " + (exception?.ToString() ?? "the answer had nothing to show"),
            "",
            "response: " + response).ReplaceLineEndings("\r\n");
    }

    private static void CopyText(string text)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
    }

    private async void RetryPage()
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
        if (page.Kind == PageKind.Home)
        {
            if (string.IsNullOrWhiteSpace(page.AvatarUrl)) page.AvatarUrl = account.AvatarUrl;
            page.BannerUrl = account.BannerUrl.Length > 0 ? account.BannerUrl : page.BannerUrl;
            if (string.IsNullOrWhiteSpace(page.AccountName)) page.AccountName = account.Name;
            if (savedLibrary.Playlists.Count > 0)
                page.HomePlaylists = savedLibrary.Playlists;
            else if (page.HomePlaylists.Count == 0)
                page.HomePlaylists = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                    card.MediaKind == CardKind.Playlist
                    || (card.Href ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)
                    || (card.Href ?? "").Contains("/browse/VL", StringComparison.OrdinalIgnoreCase)).Take(8).ToList();
        }
        var isOwnPage = IsLoggedIn && page.Kind == PageKind.Profile && account.IsOwnPage(page.Href);
        if (isOwnPage)
        {
            if (page.Title is "" or PageKind.Profile) page.Title = account.Name;
            if (page.Subtitle.Length == 0) page.Subtitle = account.Handle;
            if (page.AvatarUrl.Length == 0) page.AvatarUrl = account.AvatarUrl;
        }
        ApplySavedTrackOrder(page);
        PageStatusText.Visibility = Visibility.Collapsed;
        if (page.Kind is not PageKind.Detail and not PageKind.Album and not PageKind.Playlist)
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
            CreateNativeCard,
            OnNativeTrackClicked,
            OnNativeShelfWheel,
            OnLibraryTabClicked,
            searchTab,
            OnSearchTabClicked,
            new NativePageActions
            {
                PlaylistSaveHandler = OnPlaylistSaveClicked,
                PlaylistDeleteHandler = OnPlaylistDeleteClicked,
                PlaylistLinkHandler = OnPlaylistLinkClicked,
                SubscribeHandler = isOwnPage ? null : OnProfileSubscribeClicked,
                ProfileTabHandler = OnProfileTabClicked,
                PlaylistDragBinder = EnablePlaylistDrag,
                ProfileTab = profileTab,
                Backdrop = NativePageBackdrop,
                Overlay = NativePageOverlay,
                OwnHomePicture = IsOwnPictureShown ? HomePicture.FilePath : "",
                HomePictureOpacity = settingsService.Settings.Home.PictureOpacity,
                ChannelPictureOpacity = settingsService.Settings.Home.ChannelPictureOpacity,
                EmptyText = settingsService.Settings.Home.EmptyText,
                FontFamily = settingsService.Settings.Window.FontFamily,
                HomeGreeting = page.Kind == PageKind.Home && account.Name.Length > 0
                    ? (settingsService.Settings.Home.GreetingTemplate ?? "haii {user} (´꒳`)").Replace("{user}", account.Name)
                    : (page.Kind == PageKind.Home && !string.IsNullOrWhiteSpace(page.AccountName)
                        ? (settingsService.Settings.Home.GreetingTemplate ?? "haii {user} (´꒳`)").Replace("{user}", page.AccountName)
                        : null),
                ShowHomePlaylists = settingsService.Settings.Home.ShowHomePlaylists,
                ShowRecommendations = settingsService.Settings.Home.ShowRecommendations,
            },
            animate);
        pageScroll.JumpTo(0);
        MotionHelper.Reset(PageHost);
        if (animate) MotionHelper.SlidePageIn(PageHost);
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
        if (!ShouldShowWebViewSurface())
            SetWebViewHostMode(WebViewHostMode.Hidden);
        _ = FreeOldPagesAsync(generation);
        // A short first part can leave nothing to scroll.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, LoadMoreNearPageEnd);
    }

    private Button CreateNativeCard(HomeCard card)
    {
        var button = nativePageRenderer.ShelfRenderer.CreateCard(card, GetThemeBrush, OnNativeCardClicked, OnCardPointerEntered, OnCardPointerExited);
        if (button.Tag is not HomeShelfRenderer.HomeCardVisual { Author: { } author }) return button;
        author.Tapped += OnAuthorTapped;
        nativePageRenderer.ShelfRenderer.Cleanup.Add(Unsubscribe);
        return button;

        void Unsubscribe() => author.Tapped -= OnAuthorTapped;
    }

    private async Task FreeOldPagesAsync(int generation)
    {
        await Task.Delay(OldPageFreeDelayMs);
        if (generation == pageLoadGeneration) await FreeUnusedAsync();
    }

    private static async Task FreeUnusedAsync()
    {
        ImageCache.DropUnused();
        await MemoryHelper.FreeUnusedAsync();
    }

    private async Task WaitForFirstImagesAsync(CatalogPage page)
    {
        var urls = nativePageRenderer.FirstVisibleImageUrls(page).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        if (urls.Count == 0) return;
        var loads = urls.Select(url => ImageCache.GetExactAsync(ImageFallbackHelper.LowResUrl(url), DispatcherQueue, ImageCache.SizeFor(HomeShelfRenderer.CardArtSize))).ToArray();
        if (string.Equals(page.Kind, PageKind.Search, StringComparison.OrdinalIgnoreCase)) return;
        await Task.WhenAny(Task.WhenAll(loads), Task.Delay(900));
    }

    private async void OnNativeCardClicked(object sender, RoutedEventArgs e)
    {
        if (trackReorderController.ConsumeIgnoredClick() || RowDrag.IsDragging)
            return;
        if (sender is not Button { Tag: HomeShelfRenderer.HomeCardVisual visual } button) return;
        if (visual.Card.MediaKind == CardKind.NewPlaylist) ShowNewPlaylistFlyout(button);
        else if (visual.Card.MediaKind == CardKind.Shuffle) await ShuffleLibraryAsync();
        else
            await OpenCardAsync(visual.Card.Href, visual.Card.Title, visual.Card.Subtitle, visual.Card.ThumbnailUrl, visual.Card.MediaKind == CardKind.Video);
    }

    private async void OnAuthorTapped(object sender, TappedRoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is TextBlock { Tag: string channelHref } && !string.IsNullOrWhiteSpace(channelHref))
            await OpenNativePageAsync(PageKind.Profile, channelHref, pushHistory: true);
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
            await OpenCardAsync(visual.Card.Href, visual.Card.Title, visual.Card.Subtitle, visual.Card.ThumbnailUrl, visual.Card.MediaKind == CardKind.Video);
    }

    private async Task OpenCardAsync(string href, string? title = null, string? channel = null, string? thumbnailUrl = null, bool? isVideo = null, bool fromQueue = false, bool fromPlaylist = false)
    {
        if (string.IsNullOrWhiteSpace(href)) return;
        href = YoutubeUrlHelper.CanonicalizeHref(href);
        if (YoutubeUrlHelper.IsWatchUrl(href) || href.Contains("v=", StringComparison.OrdinalIgnoreCase))
        {
            ApplyOptimisticNowPlaying(href, title, channel, thumbnailUrl, isVideo);
            var playTask = PlayHrefAsync(href, fromQueue, fromPlaylist);
            if (!isPlayerPageVisible)
                await ShowPlayerPageAsync(playTask);
            else
                await playTask;
            return;
        }
        await OpenNativePageAsync(YoutubeUrlHelper.SectionForUrl(href), href, pushHistory: true);
    }

    private void ApplyOptimisticNowPlaying(string href, string? title, string? channel, string? thumbnailUrl, bool? isVideo)
    {
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        var previousId = lastNowPlaying?.VideoId;
        var next = lastNowPlaying ?? new NowPlaying();
        next.VideoId = string.IsNullOrWhiteSpace(videoId) ? next.VideoId : videoId;
        // Without a title the player fills it in, instead of showing the one of the song before.
        if (!string.IsNullOrWhiteSpace(title) || next.VideoId != previousId) next.Title = title ?? "";
        if (!string.IsNullOrWhiteSpace(channel) || next.VideoId != previousId) next.Channel = channel ?? "";
        if (!string.IsNullOrWhiteSpace(thumbnailUrl)) next.ThumbnailUrl = thumbnailUrl;
        else if (!string.IsNullOrWhiteSpace(videoId)) next.ThumbnailUrl = "https://i.ytimg.com/vi/" + videoId + "/hqdefault.jpg";
        if (isVideo is bool videoFlag) next.IsVideo = videoFlag;
        else if (!string.Equals(videoId, previousId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(previousId))
            next.IsVideo = YoutubeUrlHelper.IsRegularYoutubeUrl(href) || (isPlayerPageVisible && ToggleShowsVideo() && lastNowPlaying?.IsVideo == true);
        if (next.VideoId != previousId)
        {
            next.PositionSeconds = 0;
            next.DurationSeconds = 0;
        }
        next.IsPaused = false;
        next.HasEnded = false;
        next.IsWaiting = true;
        lastNowPlaying = next;
        optimisticVideoId = next.VideoId ?? "";
        optimisticUntilUtc = DateTime.UtcNow.AddSeconds(6);
        UpdatePlayerUi(next);
        _ = UpdateDiscordPresenceIfChangedAsync(next);
    }

    // Plays the songs of the library page in a random order. Songs that are not loaded yet join the queue later.
    private async Task ShuffleLibraryAsync()
    {
        if (currentPage is not { Kind: PageKind.Library } page) return;
        var tracks = InnerTubeParser.ToTracks(page.Shelves.SelectMany(shelf => shelf.Cards)).ToArray();
        if (tracks.Length == 0) return;
        Random.Shared.Shuffle(tracks);
        playlistQueueOwned = true;
        isQueueShuffled = true;
        activePlaylistId = "";
        queuePageUrl = "";
        activePlaylistKey = "";
        queueNextToken = page.NextToken;
        queueLocallyReordered = false;
        lastQueueSignature = "";
        lastQueueTracks.Clear();
        lastQueueTracks.AddRange(tracks);
        await OpenCardAsync(tracks[0].Href, tracks[0].Title, tracks[0].Subtitle, tracks[0].ThumbnailUrl, isVideo: null, fromQueue: true);
    }

    private async Task PlayHrefAsync(string href, bool fromQueue = false, bool fromPlaylist = false, double startSeconds = 0)
    {
        if (songLoader is null || playerService is null) return;
        songToResume = null;
        _ = SwapPlayerVideoAsync();
        href = AttachPlaylistContext(href, fromQueue, fromPlaylist);
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
        var token = songLoader.BeginPlay();
        BeginQueueForPlay(videoId, fromQueue, fromPlaylist);
        await songLoader.PlayAsync(href, token, startSeconds);
        // A newer song was picked while this one was starting.
        if (!songLoader.IsPlayCurrent(token)) return;
        await playerService.TurnOffYoutubeRepeatAsync();
        await playerService.EnsurePlaybackAsync();
        await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
        await playerService.SetMutedAsync(playerService.LastMuted);
        await RefreshTrackVideoFlagAsync();
        if (IsNearQueueEnd()) _ = LoadMoreAsync(queueNextToken);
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
        isQueueShuffled = false;
        lastQueueSignature = "";
        lastQueueVideoId = "";
        queueRefreshAttempts = 0;
        queueLocallyReordered = false;
        lastQueueTracks.Clear();
        if (fromPlaylist && SeedPlaylistQueue(videoId)) return;
        playlistQueueOwned = false;
        queueNextToken = "";
        activePlaylistId = "";
        activePlaylistKey = "";
        // Asked now and not when the song has started, so the list is there before the player page opens.
        if (lastNowPlaying?.VideoId == videoId) _ = RefreshQueueAsync();
    }

    private bool IsNearQueueEnd() =>
        playlistQueueOwned && QueueIndexOf(lastNowPlaying?.VideoId) >= lastQueueTracks.Count - LoadMoreSongsBeforeEnd;

    private void LoadMoreNearPageEnd()
    {
        if (currentPage is not { NextToken.Length: > 0 } page || NativePageScrollViewer.Visibility != Visibility.Visible) return;
        if (page.Kind == PageKind.Profile && profileTab != PageTab.Videos) return;
        if (NativePageScrollViewer.ScrollableHeight - NativePageScrollViewer.VerticalOffset < LoadMoreBeforePageEnd)
            _ = LoadMoreAsync(page.NextToken);
    }

    // The next part of a long list, for the page and the queue that wait for it. Asked once, also when both need it.
    private Task LoadMoreAsync(string token)
    {
        if (token.Length == 0) return Task.CompletedTask;
        if (!partLoads.TryGetValue(token, out var load))
            partLoads[token] = load = LoadPartAsync(token);
        return load;
    }

    private async Task LoadPartAsync(string token)
    {
        CatalogMore more;
        try
        {
            var isUploads = currentPage is { Kind: PageKind.Profile } channel && channel.NextToken == token;
            more = isUploads ? await innerTubeCatalog.LoadMoreUploadsAsync(token) : await innerTubeCatalog.LoadMoreAsync(token);
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            // Stays in partLoads, so scrolling does not repeat it all the time. Opening a page allows it again.
            ErrorLog.Write("next part of a list", exception);
            return;
        }

        if (currentPage is { } page && page.NextToken == token) AddPart(page, more);
        if (playlistQueueOwned && queueNextToken == token)
        {
            queueNextToken = more.NextToken;
            var added = more.Tracks.Select(WithActivePlaylistId).ToArray();
            if (isQueueShuffled) Random.Shared.Shuffle(added);
            lastQueueTracks.AddRange(added);
            if (isPlayerPageVisible) RenderQueue(lastQueueTracks.ToList());
        }
        partLoads.Remove(token);
    }

    private void AddPart(CatalogPage page, CatalogMore more)
    {
        page.NextToken = more.NextToken;
        if (page.Kind == PageKind.Profile)
        {
            page.Uploads.AddRange(more.Cards);
            // Another tab can be open by now.
            if (profileTab == PageTab.Videos) nativePageRenderer.AppendCards(NativePageContent, more.Cards, CreateNativeCard);
        }
        else if (page.Kind == PageKind.Library)
        {
            if (page.Shelves.LastOrDefault() is not { } shelf) return;
            shelf.Cards.AddRange(more.Cards);
            nativePageRenderer.AppendCards(NativePageContent, more.Cards, CreateNativeCard);
        }
        else
        {
            var firstIndex = page.Tracks.Count;
            page.Tracks.AddRange(more.Tracks);
            nativePageRenderer.AppendTracks(NativePageContent, more.Tracks, firstIndex, GetThemeBrush, OnNativeTrackClicked, EnablePlaylistDrag);
        }
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, LoadMoreNearPageEnd);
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
        queuePageUrl = currentPage.Href;
        activePlaylistKey = CacheKeyFor(currentSection == PageKind.Player ? playerReturnSection : currentSection, currentPage.Href ?? currentUrl);
        playlistQueueOwned = true;
        lastQueueTracks.AddRange(currentPage.Tracks.Select(track => WithActivePlaylistId(track)));
        lastQueueSignature = string.Join("|", lastQueueTracks.Select(track => track.Href + track.Title));
        lastQueueVideoId = videoId;
        lastQueueCount = lastQueueTracks.Count;
        queueNextToken = currentPage.NextToken;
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
        Duration = track.Duration,
        IsSavedSong = track.IsSavedSong,
        Artists = track.Artists,
    };

    private bool IsActivePlaylistPage()
    {
        if (!playlistQueueOwned || currentPage is null) return false;
        var section = currentSection == PageKind.Player ? playerReturnSection : currentSection;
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
        await RunPlayerRevealAsync("player open", SwitchPageAsync);
        ShowPlayerVideoIfReady();
        _ = SyncVideoSurfaceLayoutSoonAsync();
        await SyncPlaybackAsync();

        Task SwitchPageAsync() => SwitchToPlayerPageAsync(playTask);
    }

    // Closes the droplet over the untouched page, switches the page while nothing is visible, then opens on the finished page.
    // It always opens again and clears the flag, so one failed request cannot lock the player.
    private async Task RunPlayerRevealAsync(string context, Func<Task> switchPage)
    {
        var generation = pageLoadGeneration;
        var section = currentSection;
        isPlayerRevealAnimating = true;
        ContentHost.IsHitTestVisible = false;
        videoCornerOverlay.Hide();
        try
        {
            await ShowVideoStillAsync();
            await MotionHelper.RevealCircleAsync(ContentHost, expand: false);
            // The rail still works during the animation. If another page was opened with it, that page stays.
            if (generation == pageLoadGeneration && section == currentSection)
                await switchPage();
        }
        catch (Exception exception)
        {
            ErrorLog.Write(context, exception);
        }
        try
        {
            if (isPlayerPageVisible) await ShowVideoStillAsync();
            await MotionHelper.RevealCircleAsync(ContentHost, expand: true);
        }
        finally
        {
            isPlayerRevealAnimating = false;
            _ = HideVideoStillAsync();
            ContentHost.IsHitTestVisible = true;
        }
    }

    // Windows cuts the web view with straight edges only. A solid page covers the rest of it, but acrylic is see-through,
    // so the droplet would look square. A picture of the video is cut round like everything else.
    private async Task ShowVideoStillAsync()
    {
        if (!ThemeService.IsAcrylic || !isPlayerPageVisible || !isPlayerVideoShown || WebViewHost.Opacity == 0) return;
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            await YoutubeWebView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, stream)
                .AsTask().WaitAsync(TimeSpan.FromMilliseconds(VideoStillTimeoutMs));
            stream.Seek(0);
            var still = new BitmapImage();
            await still.SetSourceAsync(stream);
            VideoFrame.Background = new ImageBrush { ImageSource = still, Stretch = Stretch.UniformToFill };
            await Task.Delay(MotionHelper.FrameMs);
        }
        catch (Exception exception)
        {
            // The frame then shows its own color during the droplet.
            ErrorLog.Write("video still", exception);
        }
        isVideoStillShown = true;
        WebViewHost.Opacity = 0;
        videoCornerOverlay.Hide();
    }

    private async Task HideVideoStillAsync()
    {
        if (!isVideoStillShown) return;
        isVideoStillShown = false;
        ShowPlayerVideoIfReady();
        // The video is on the screen again before the picture below it goes away.
        await Task.Delay(MotionHelper.FadeMs);
        if (!isVideoStillShown) VideoFrame.Background = GetThemeBrush("LeafDeepBrush");
    }

    private async Task SwitchToPlayerPageAsync(Task? playTask)
    {
        if (!isPlayerPageVisible)
        {
            playerReturnSection = currentSection == PageKind.Player ? playerReturnSection : currentSection;
            playerReturnUrl = currentUrl;
            history.Push(new NativeRoute { Section = currentSection, Url = currentUrl });
        }
        currentSection = PageKind.Player;
        UpdateRailIcons();
        isLoginVisible = false;
        LoginChrome.Visibility = Visibility.Collapsed;
        HideSettings();
        NativePageScrollViewer.Visibility = Visibility.Collapsed;
        PlayerPageHost.Visibility = Visibility.Visible;
        MotionHelper.SetOpacity(PlayerCoverHost, 1);
        PlayerCoverHost.Visibility = Visibility.Visible;
        VideoFrame.Visibility = Visibility.Collapsed;
        MotionHelper.Reset(PageHost);
        isPlayerPageVisible = true;
        ShowArtists();
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        isPlayerVideoShown = false;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        UpdatePlayerModeToggle(animate: false);

        var generation = ++playerSceneGeneration;
        var prepare = PreparePlayerSceneAsync(playTask, generation);
        if (await Task.WhenAny(prepare, Task.Delay(PlayerSceneTimeoutMs)) == prepare)
        {
            await prepare;
            return;
        }
        // Too slow. Open with the cover, the video follows once it is ready.
        generation = ++playerSceneGeneration;
        if (!isPreparingPlayerSurface) _ = ShowVideoWhenStartedAsync(playTask, generation);
    }

    private async Task ShowVideoWhenStartedAsync(Task? playTask, int generation)
    {
        try
        {
            await (songStart = WaitForSongAsync());
        }
        catch (Exception exception)
        {
            ErrorLog.Write("song start", exception);
        }
        if (generation == playerSceneGeneration && isPlayerPageVisible && !isPlayerVideoShown && !isPreparingPlayerSurface)
            ApplyPlayerSurfaceMode();

        async Task WaitForSongAsync()
        {
            if (playTask is not null) await playTask;
            await DetectTrackVideoAsync();
        }
    }

    private async Task PreparePlayerSceneAsync(Task? playTask, int generation)
    {
        bool IsOutdated() => generation != playerSceneGeneration || !isPlayerPageVisible;
        try
        {
            RenderPlayerQueue();
            if (playTask is not null) await playTask;
            if (IsOutdated()) return;
            _ = RefreshQueueAsync();
            await DetectTrackVideoAsync();
            if (IsOutdated()) return;

            if (IsVideoSurfaceActive())
            {
                lastAppliedVideoSurface = true;
                injectionService.IsVideoSurfaceEnabled = true;
                injectionService.IsVideoModeWanted = true;
                LayoutPlayerVideoFrame();
                await PreparePlayerSurfaceAsync(true, ++playerSurfaceGeneration);
                if (IsOutdated()) return;
                if (isVideoSurfaceReady)
                {
                    ShowPlayerVideo();
                    await WaitForVideoFitAsync();
                }
            }
            else
                ApplyPlayerSurfaceMode();

            await Task.WhenAny(Task.WhenAll(WaitForQueueAsync(), LoadPlayerCoverAsync()), Task.Delay(PlayerDetailsTimeoutMs));
            if (IsOutdated()) return;
            PlayerPageHost.UpdateLayout();
            MaybeAutoscrollQueue(force: true);
        }
        catch (Exception exception)
        {
            ErrorLog.Write("player scene", exception);
        }
    }

    private async Task LoadPlayerCoverAsync()
    {
        if (lastNowPlaying is null) return;
        var dispatcher = new CoverArtController.DispatcherQueueSafe(DispatcherQueue);
        await playerCoverController.SetAsync(PlayerPageArtFront, PlayerPageArtBack, ResolveNowPlayingThumbnail(lastNowPlaying), dispatcher);
    }

    private async Task WaitForQueueAsync()
    {
        while (queueLoadingVideoId.Length > 0 && isPlayerRevealAnimating)
            await Task.Delay(ScenePollMs);
        // Otherwise the covers pop up one by one after the page has opened.
        var firstVisible = Math.Max(0, QueueIndexOf(lastNowPlaying?.VideoId));
        await Task.WhenAll(queueCubes.Skip(firstVisible).Take(VisibleQueueCubes).Select(cube => cube.ArtLoaded));
    }

    // The web page needs a moment to resize to the video frame.
    private async Task WaitForVideoFitAsync()
    {
        var width = WebViewHost.Width.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (var attempt = 0; attempt < VideoFitAttempts; attempt++)
        {
            await Task.Delay(ScenePollMs);
            var fits = await YoutubeWebView.ExecuteScriptAsync(
                $"typeof window.__leafPinVideoSurface === 'function' && window.__leafPinVideoSurface() && Math.abs(window.innerWidth - {width}) <= 2");
            if (fits == "true") return;
        }
    }

    private void RenderPlayerQueue()
    {
        if (lastQueueTracks.Count > 1)
            RenderQueue(lastQueueTracks.ToList());
        else
            RenderCurrentTrackQueue();
        MaybeAutoscrollQueue(force: true);
    }

    // The shown page can already have more parts of a long list than the one that was just loaded.
    private static bool IsSameLength(int shown, int loaded, CatalogPage loadedPage) =>
        shown == loaded || (shown > loaded && loadedPage.NextToken.Length > 0);

    private static bool CatalogPageContentMatches(CatalogPage? left, CatalogPage? right)
    {
        if (left is null || right is null) return false;
        if (!string.Equals(left.Title, right.Title, StringComparison.Ordinal)
            || !IsSameLength(left.Tracks.Count, right.Tracks.Count, right)
            || left.Shelves.Count != right.Shelves.Count
            || left.IsSaved != right.IsSaved
            || left.IsSubscribed != right.IsSubscribed
            || left.Uploads.FirstOrDefault()?.Href != right.Uploads.FirstOrDefault()?.Href)
            return false;
        for (var index = 0; index < right.Tracks.Count; index++)
        {
            if (!string.Equals(left.Tracks[index].Href, right.Tracks[index].Href, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(left.Tracks[index].Title, right.Tracks[index].Title, StringComparison.Ordinal))
                return false;
        }
        for (var shelfIndex = 0; shelfIndex < left.Shelves.Count; shelfIndex++)
        {
            var leftCards = left.Shelves[shelfIndex].Cards;
            var rightCards = right.Shelves[shelfIndex].Cards;
            if (!IsSameLength(leftCards.Count, rightCards.Count, right)) return false;
            for (var cardIndex = 0; cardIndex < rightCards.Count; cardIndex++)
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
        lastNowPlaying.IsVideo = nowPlaying.IsVideo;
    }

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
        Href = string.IsNullOrWhiteSpace(nowPlaying.VideoId) ? "" : MusicUrl.Watch + nowPlaying.VideoId,
        Duration = nowPlaying.DurationSeconds > 0 ? FormatTime(nowPlaying.DurationSeconds) : "",
    };

    private void RenderQueue(IReadOnlyList<CatalogTrack> tracks)
    {
        var signature = string.Join("|", tracks.Select(track => track.Href + track.Title));
        if (signature == lastQueueSignature && QueueCubesMatch(tracks))
        {
            HighlightQueue();
            return;
        }
        lastQueueSignature = signature;
        lastQueueCount = tracks.Count;
        lastQueueTracks.Clear();
        lastQueueTracks.AddRange(tracks);

        // Songs that are already shown keep their cube. Making all of them again makes the whole list flicker.
        var oldCubes = queueCubes.ToList();
        queueCubes.Clear();
        var newCount = 0;
        foreach (var track in tracks)
        {
            var videoId = YoutubeUrlHelper.ReadVideoId(track.Href);
            var cube = oldCubes.Find(old => old.VideoId == videoId);
            if (cube is not null)
            {
                oldCubes.Remove(cube);
                cube.Change(track);
            }
            else
            {
                cube = new QueueCube(track, GetThemeBrush, OnNativeTrackClicked);
                if (!isPlayerRevealAnimating) MotionHelper.DropIn(cube.Button, 20 + newCount++ * 8);
            }
            queueCubes.Add(cube);
        }
        foreach (var cube in oldCubes) cube.Close();
        PlaceQueueCubes();
        HighlightQueue();
        // The scrolling needs to know where the new cubes are.
        if (isPlayerPageVisible) QueueHost.UpdateLayout();
        MaybeAutoscrollQueue(force: true);
    }

    // Two in a row. Rows that did not change are not touched.
    private void PlaceQueueCubes()
    {
        if (QueueHost.Children.FirstOrDefault() is not StackPanel grid)
        {
            grid = new StackPanel { Spacing = 8 };
            QueueHost.Children.Add(grid);
        }
        var rows = queueCubes.Select(cube => cube.Button).Chunk(2).ToList();
        var same = 0;
        while (same < rows.Count && same < grid.Children.Count && ((StackPanel)grid.Children[same]).Children.SequenceEqual(rows[same])) same++;
        for (var index = grid.Children.Count - 1; index >= same; index--)
        {
            ((StackPanel)grid.Children[index]).Children.Clear();
            grid.Children.RemoveAt(index);
        }
        foreach (var cubes in rows.Skip(same))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            foreach (var cube in cubes) row.Children.Add(cube);
            grid.Children.Add(row);
        }
    }

    private void StyleQueueCube(Button cube, bool isCurrent, bool isNext)
    {
        if (cube.Content is not Border frame) return;
        // Only the color changes. Another thickness would resize the cover and make it flicker.
        var border = isCurrent ? GetThemeBrush("LeafAccentBrush") : isNext ? GetThemeBrush("LeafBorderBrush") : null;
        if (!ReferenceEquals(frame.BorderBrush, border)) frame.BorderBrush = border;
        if (frame.Child is Grid cover)
        {
            var existing = cover.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == "QueueWaveHost");
            if (existing is not null) cover.Children.Remove(existing);
        }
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
            QueueScrollViewer.ChangeView(null, target, null, disableAnimation: isPlayerRevealAnimating);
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
            var tracks = await innerTubeCatalog.LoadRadioQueueAsync(videoId);
            UpdateInnerTubeDump();
            if (tracks.Count == 0) return;
            await LoadQueueCoversAsync(tracks);
            if (playlistQueueOwned || lastNowPlaying?.VideoId != videoId) return;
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

    // New songs are shown together with their covers. Otherwise they are empty first and the whole list flickers.
    private async Task LoadQueueCoversAsync(List<CatalogTrack> tracks)
    {
        var size = ImageCache.SizeFor(HomeShelfRenderer.QueueCubeSize);
        var covers = tracks.Take(VisibleQueueCubes).Select(track =>
            ImageCache.GetExactAsync(ImageFallbackHelper.LowResUrl(track.ThumbnailUrl, track.Href), DispatcherQueue, size));
        await Task.WhenAny(Task.WhenAll(covers), Task.Delay(PlayerDetailsTimeoutMs));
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
            if (!video)
            {
                await FadeOutPlayerVideoAsync();
                if (generation != playerSurfaceGeneration) return;
            }
            if (!video || !isVideoSurfaceReady)
            {
                isVideoSurfaceReady = false;
                SetWebViewHostMode(WebViewHostMode.Hidden);
            }
            if (!video)
            {
                await YoutubeWebView.ExecuteScriptAsync("typeof window.__leafClearVideoSurface === 'function' && window.__leafClearVideoSurface()");
            }
            await injectionService.SetVideoModeAsync(YoutubeWebView, settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture);
            if (!video || !isVideoSurfaceReady)
                await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
            if (generation != playerSurfaceGeneration) return;
            if (video)
            {
                if (!isVideoSurfaceReady)
                    SetWebViewHostMode(WebViewHostMode.Hidden);
                LayoutPlayerVideoFrame();
                for (var sizeAttempt = 0; sizeAttempt < 8 && IsVideoSurfaceActive() && generation == playerSurfaceGeneration; sizeAttempt++)
                {
                    await videoSurfaceController.RefreshSizeAsync(YoutubeWebView);
                    if (videoSurfaceController.VideoWidth > 0 && videoSurfaceController.VideoHeight > 0)
                        break;
                    await Task.Delay(50);
                }
                LayoutPlayerVideoFrame();
                VideoFrame.UpdateLayout();
                await injectionService.SetVideoModeAsync(YoutubeWebView, true);
                await injectionService.ApplyPlaybackHelpersAsync(YoutubeWebView);
                var pinned = false;
                for (var attempt = 0; attempt < 10 && IsVideoSurfaceActive() && generation == playerSurfaceGeneration; attempt++)
                {
                    await videoSurfaceController.RefreshSizeAsync(YoutubeWebView);
                    LayoutPlayerVideoFrame();
                    var raw = await YoutubeWebView.ExecuteScriptAsync("typeof window.__leafPinVideoSurface === 'function' ? window.__leafPinVideoSurface() : false");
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
                    await FadeOutPlayerVideoAsync();
                    if (generation != playerSurfaceGeneration) return;
                    VideoFrame.Visibility = Visibility.Collapsed;
                    SetWebViewHostMode(WebViewHostMode.Hidden);
                }
                return;
            }

            if (playerService is not null)
                await playerService.ClosePlayerPageAsync();
            if (generation != playerSurfaceGeneration) return;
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
        isPlayerPageVisible
        && settingsService.Settings.YoutubeMusic.IsVideosInsteadOfPicture
        && lastNowPlaying?.IsVideo == true;

    private bool ShouldShowWebViewSurface() => isLoginVisible || (isPlayerPageVisible && !isVideoStillShown && (!isPlayerRevealAnimating || isPlayerVideoShown) && !isThemeRevealAnimating && ((IsVideoSurfaceActive() && isVideoSurfaceReady) || isSwappingPlayerVideo || !playerVideoFadeOut.IsCompleted));

    private void LayoutPlayerVideoFrame()
    {
        PlayerPageHost.UpdateLayout();
        PlayerStage.UpdateLayout();
        if (!IsVideoSurfaceActive() || isResizingPlayerVideo) return;
        SizePlayerVideoFrame();
        VideoFrame.Visibility = Visibility.Visible;
        if (!isPlayerVideoShown && playerVideoFadeOut.IsCompleted) MotionHelper.SetOpacity(VideoFrame, 0);
        VideoFrame.UpdateLayout();
        ApplyVideoThemeCorners();
    }

    private void SizePlayerVideoFrame()
    {
        var fallbackWidth = Math.Max(0, PageHost.ActualWidth - 268 - 42);
        var fallbackHeight = Math.Max(0, PageHost.ActualHeight - 80);
        videoSurfaceController.LayoutFrame(PlayerStage, VideoFrame, fallbackWidth, fallbackHeight);
    }

    private bool NeedsVideoSwap() => isPlayerPageVisible && isPlayerVideoShown && !isPlayerRevealAnimating && ToggleShowsVideo()
        && lastNowPlaying?.VideoId is { Length: > 0 } videoId && videoId != shownPlayerVideoId;

    // Another song starts while a video is shown. The frame stays, only the picture in it fades out and the next one in.
    private async Task SwapPlayerVideoAsync()
    {
        if (isSwappingPlayerVideo || isFadingInPlayerVideo || !NeedsVideoSwap()) return;
        isSwappingPlayerVideo = true;
        try
        {
            videoCornerOverlay.Hide();
            await HidePictureAsync();
            if (!isPlayerPageVisible) return;
            // One more song can be picked while the one before it still loads.
            while (NeedsVideoSwap())
            {
                var videoId = lastNowPlaying?.VideoId ?? "";
                if (!await WaitForNextVideoAsync()) break;
                await ResizePlayerVideoAsync();
                shownPlayerVideoId = videoId;
            }
            if (!isPlayerPageVisible || !isPlayerVideoShown) return;
            if (!NeedsVideoSwap() && IsVideoSurfaceActive())
            {
                await ShowPictureAsync();
                return;
            }
            // The next song has no video.
            isVideoSurfaceReady = false;
            await FadeOutPlayerVideoAsync();
            ApplyPlayerSurfaceMode();
        }
        catch (Exception exception)
        {
            ErrorLog.Write("next video", exception);
            ShowPictureAtOnce();
        }
        finally
        {
            isSwappingPlayerVideo = false;
            if (ShouldShowWebViewSurface()) SyncVideoSurfaceLayout();
        }
    }

    // The web view must never be half see-through, see video-surface.js. So the picture fades into the color of the frame first.
    private async Task HidePictureAsync()
    {
        await TintPictureAsync(isTinted: true, MotionHelper.FadeMs);
        await Task.Delay(MotionHelper.FadeMs + MotionHelper.FrameMs);
        MotionHelper.SetOpacity(YoutubeWebView, 0);
    }

    private async Task ShowPictureAsync()
    {
        MotionHelper.SetOpacity(YoutubeWebView, 1);
        await Task.Delay(MotionHelper.FrameMs);
        await TintPictureAsync(isTinted: false, MotionHelper.FadeMs);
        await Task.Delay(MotionHelper.FadeMs);
    }

    private void ShowPictureAtOnce()
    {
        MotionHelper.SetOpacity(YoutubeWebView, 1);
        _ = TintPictureAsync(isTinted: false, durationMs: 0);
    }

    private Task TintPictureAsync(bool isTinted, int durationMs) =>
        injectionService.TintVideoAsync(YoutubeWebView, ThemeService.ToCss(ThemeService.GetColor("LeafDeepBrush")), isTinted, durationMs);

    // False when the song has no video.
    private async Task<bool> WaitForNextVideoAsync()
    {
        var withoutPicture = 0;
        for (var attempt = 0; attempt < NextVideoAttempts && NeedsVideoSwap() && playerService is not null; attempt++)
        {
            var hasPicture = await playerService.HasPictureAsync(lastNowPlaying?.VideoId ?? "");
            if (hasPicture == true)
            {
                await RefreshTrackVideoFlagAsync();
                return IsVideoSurfaceActive();
            }
            withoutPicture = hasPicture == false ? withoutPicture + 1 : 0;
            if (withoutPicture >= NoPictureAttempts) return false;
            await Task.Delay(NextVideoPollMs);
        }
        return false;
    }

    // The frame grows or shrinks to the shape of the next video while nothing is in it.
    private async Task ResizePlayerVideoAsync()
    {
        isResizingPlayerVideo = true;
        try
        {
            await injectionService.SetVideoModeAsync(YoutubeWebView, true);
            await videoSurfaceController.RefreshSizeAsync(YoutubeWebView);
            var width = VideoFrame.ActualWidth;
            var height = VideoFrame.ActualHeight;
            SizePlayerVideoFrame();
            if (Math.Abs(VideoFrame.Width - width) > 2 || Math.Abs(VideoFrame.Height - height) > 2)
            {
                MotionHelper.ResizeFrom(VideoFrame, width, height);
                await Task.Delay(MotionHelper.ResizeMs);
            }
        }
        finally
        {
            isResizingPlayerVideo = false;
        }
        SyncVideoSurfaceLayout();
        await WaitForVideoFitAsync();
    }

    // The cover fades in below it.
    private Task FadeOutPlayerVideoAsync()
    {
        if (isPlayerVideoShown) playerVideoFadeOut = FadeOutAsync();
        return playerVideoFadeOut;

        async Task FadeOutAsync()
        {
            isPlayerVideoShown = false;
            videoCornerOverlay.Hide();
            if (YoutubeWebView.Opacity > 0) await HidePictureAsync();
            if (!isPlayerPageVisible) return;
            MotionHelper.FadeIn(PlayerCoverHost);
            MotionHelper.Fade(VideoFrame, 0);
            await Task.Delay(MotionHelper.FadeMs);
        }
    }

    private bool CanShowPlayerVideo() =>
        isPlayerPageVisible && !isPlayerRevealAnimating && !isThemeRevealAnimating && IsVideoSurfaceActive() && isVideoSurfaceReady;

    // The video gets its size while it is invisible, and only then replaces the cover.
    private async Task FadeInPlayerVideoAsync()
    {
        if (isFadingInPlayerVideo || isSwappingPlayerVideo) return;
        isFadingInPlayerVideo = true;
        try
        {
            await playerVideoFadeOut;
            if (!CanShowPlayerVideo()) return;
            MotionHelper.SetOpacity(YoutubeWebView, 0);
            await TintPictureAsync(isTinted: true, durationMs: 0);
            LayoutPlayerVideoFrame();
            SetWebViewHostMode(WebViewHostMode.Video);
            await WaitForVideoFitAsync();
            var videoId = playerService is null ? "" : await playerService.ReadCurrentVideoIdAsync();
            if (!CanShowPlayerVideo()) return;
            isPlayerVideoShown = true;
            shownPlayerVideoId = videoId;
            MotionHelper.Fade(PlayerCoverHost, 0);
            MotionHelper.Fade(VideoFrame, 1);
            await Task.Delay(MotionHelper.FadeMs);
            // The page can be closed, or the video hidden again, during the fade.
            if (isPlayerVideoShown) PlayerCoverHost.Visibility = Visibility.Collapsed;
            if (isPlayerPageVisible && isPlayerVideoShown) await ShowPictureAsync();
        }
        catch (Exception exception)
        {
            ErrorLog.Write("video fade", exception);
            ShowPictureAtOnce();
        }
        finally
        {
            isFadingInPlayerVideo = false;
            if (isPlayerVideoShown && ShouldShowWebViewSurface()) SyncVideoSurfaceLayout();
        }
    }

    private void ShowPlayerVideoIfReady()
    {
        if (!CanShowPlayerVideo()) return;
        if (isPlayerVideoShown) ShowPlayerVideo();
        else _ = FadeInPlayerVideoAsync();
    }

    // At once, for when the droplet is closed or the video is shown already.
    private void ShowPlayerVideo()
    {
        if (!isPlayerVideoShown) shownPlayerVideoId = lastNowPlaying?.VideoId ?? "";
        isPlayerVideoShown = true;
        if (!isSwappingPlayerVideo && !isFadingInPlayerVideo) ShowPictureAtOnce();
        LayoutPlayerVideoFrame();
        PlayerCoverHost.Visibility = Visibility.Collapsed;
        VideoFrame.Visibility = Visibility.Visible;
        MotionHelper.SetOpacity(VideoFrame, 1);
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
        if (currentIndex + delta >= lastQueueTracks.Count) await LoadMoreAsync(queueNextToken);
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
        await PlayHrefAsync(href, fromQueue: true);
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
        string.Equals(section, PageKind.Playlist, StringComparison.OrdinalIgnoreCase)
        || string.Equals(section, PageKind.Album, StringComparison.OrdinalIgnoreCase)
        || (url ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)
        || (url ?? "").Contains("/browse/MPR", StringComparison.OrdinalIgnoreCase);

    private void SetWebViewHostMode(WebViewHostMode mode)
    {
        WebViewHost.Visibility = Visibility.Visible;
        YoutubeWebView.Visibility = Visibility.Visible;
        YoutubeWebView.Width = double.NaN;
        YoutubeWebView.Height = double.NaN;
        if (mode != WebViewHostMode.Video) MotionHelper.ClearClip(WebViewHost);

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
            MotionHelper.SetOpacity(YoutubeWebView, 1);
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
        if (!IsVideoSurfaceActive() || isResizingPlayerVideo || VideoFrame.Visibility != Visibility.Visible) return false;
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
            // The video reaches a little under the border, so rounding never leaves a gap between them.
            var overlap = ThemeService.IsAcrylic ? 0 : 2;
            var inset = Math.Max(0, VideoFrame.BorderThickness.Left - overlap);
            WebViewHost.Margin = new Thickness(point.X + inset, point.Y + inset, 0, 0);
            WebViewHost.Width = Math.Max(16, VideoFrame.ActualWidth - inset * 2);
            WebViewHost.Height = Math.Max(16, VideoFrame.ActualHeight - inset * 2);
            var border = VideoFrame.BorderThickness.Left;
            MotionHelper.ClipRounded(WebViewHost, WebViewHost.Width, WebViewHost.Height, border - inset, Math.Max(0, VideoCornerRadius() - border));
            var scale = VideoFrame.XamlRoot?.RasterizationScale ?? 1.0;
            ApplyVideoThemeCorners();
            ChildWindowHelper.SetWebViewCornerRadius(WindowInterop.GetHwnd(this), (int)Math.Round(Math.Max(0, VideoCornerRadius() - inset) * scale));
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

    private async Task ShowLoginAsync(bool isChangingChannel = false)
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

        loginWindow = new LoginWindow(webViewEnvironment, isChangingChannel);
        loginWindow.LoginClosed += OnLoginClosed;
        loginWindow.Activate();
        await Task.CompletedTask;
    }

    private async void OnLoginClosed(object? sender, AccountSession? session)
    {
        if (sender is LoginWindow closed) closed.LoginClosed -= OnLoginClosed;
        loginWindow = null;
        Activate();
        if (session is not null)
            await FinishExternalLoginAsync(session);
    }

    private async Task ShowInlineLoginAsync()
    {
        isLoginVisible = true;
        isPlayerPageVisible = false;
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Collapsed;
        HideSettings();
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

    private async Task FinishExternalLoginAsync(AccountSession session)
    {
        var wasOwnPage = account.IsOwnPage(currentUrl);
        pageCacheService.InvalidateAll();
        ClearAccount();
        innerTubeClient.Session = session;
        UpdateAccountRailVisibility();
        // The hidden page was opened before the sign-in and does not know about it until it loads again.
        isAccountPageReloading = true;
        YoutubeWebView.CoreWebView2?.Reload();
        await LoadAccountAsync();
        if (wasOwnPage)
        {
            await OpenNativePageAsync(PageKind.Profile, account.PageUrl, pushHistory: false, forceRefresh: true);
            return;
        }
        await OpenNativePageAsync(currentSection == PageKind.Player ? PageKind.Home : currentSection, currentSection == PageKind.Player ? MusicUrl.Home : currentUrl, pushHistory: false, forceRefresh: true);
    }

    private async Task TryFinishLoginAsync()
    {
        if (!isLoginVisible || await AccountSession.ReadAsync(YoutubeWebView) is not { IsLoggedIn: true }) return;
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
        await OpenNativePageAsync(currentSection == PageKind.Player ? PageKind.Home : currentSection, currentSection == PageKind.Player ? MusicUrl.Home : currentUrl, pushHistory: false, forceRefresh: true);
    }

    private void OnNativeShelfWheel(object sender, PointerRoutedEventArgs e) => pageScroll.ScrollByWheel(e);

    private void OnScriptDialogOpening(CoreWebView2 sender, CoreWebView2ScriptDialogOpeningEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Accept();
        deferral.Complete();
    }

    private Brush GetThemeBrush(string key) => ThemeService.GetBrush(key);

    private void ApplyFont(string fontName)
    {
        settingsService.Settings.Window.FontFamily = FontHelper.Options.Contains(fontName, StringComparer.OrdinalIgnoreCase) ? fontName : "Outfit";
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
        FontHelper.Apply(NativePageContent, settingsService.Settings.Window.FontFamily);
    }

    private void ApplyTheme(string themeId)
    {
        ThemeService.IsAcrylic = settingsService.Settings.Window.IsAcrylicEnabled && AcrylicBackdrop.IsSupported;
        ThemeService.Apply(themeId);
        ApplyAcrylic();
        settingsService.Settings.Window.Theme = ThemeService.Current.Id;
        themeFileWatcher.Watch(ThemeService.Current.CssPath);
        ThemeService.ApplyElementTheme(ThemeRevealHost);
        taskbarPlayer.ApplyTheme();
        ApplyVideoThemeCorners();
        ApplyTitleBarButtonColors();
        ShowUpdateTextColor();
        ApplyWebViewBackground();
        if (isWebViewReady)
            _ = pluginHost.NotifyNativeEventAsync("theme", JsonSerializer.Serialize(new { theme = ThemeService.Current.Id }));
    }

    private void ApplyAcrylic()
    {
        ApplyVideoThemeCorners();
        // Behind the page while the droplet closes. With acrylic the blur is shown there.
        ThemeRevealHost.Background = ThemeService.IsAcrylic ? null : GetThemeBrush("LeafThemeBlendBrush");
        if (!ThemeService.IsAcrylic)
        {
            SystemBackdrop = null;
            return;
        }
        acrylicBackdrop ??= new AcrylicBackdrop();
        acrylicBackdrop.SetTheme(ThemeService.GetColor("LeafBackgroundBrush"), ThemeService.IsDark, ThemeService.WindowOpacity);
        if (SystemBackdrop is not null) return;
        SystemBackdrop = acrylicBackdrop;
    }

    private void ApplyTitleBarButtonColors()
    {
        var titleBar = WindowInterop.GetAppWindow(this).TitleBar;
        var foreground = ThemeService.GetColor("LeafButtonBrush");
        var hover = ThemeService.GetColor("LeafSurfaceHoverBrush");
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedForegroundColor = foreground;
        titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
        titleBar.ButtonHoverBackgroundColor = hover;
        titleBar.ButtonPressedBackgroundColor = hover;
        titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
        WindowChromeHelper.SetFrameColor(this, ThemeService.GetColor("LeafSurfaceBrush"), ThemeService.IsDark);
    }

    private void ApplyWebViewBackground()
    {
        try
        {
            // The page shows it for a moment when its size changes. The frame around the video has the same color.
            YoutubeWebView.DefaultBackgroundColor = ThemeService.GetColor("LeafDeepBrush");
        }
        catch
        {
        }
    }

    private async Task ToggleThemeAsync(string themeName)
    {
        themePicker.Close();
        if (isThemeRevealAnimating) return;
        isThemeRevealAnimating = true;
        videoCornerOverlay.Hide();
        await ShowVideoStillAsync();
        ChildWindowHelper.SetWebViewWindowsVisible(WindowInterop.GetHwnd(this), false);
        try
        {
            await MotionHelper.RevealCircleAsync(RootGrid, expand: false);
            ApplyTheme(themeName);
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
            _ = HideVideoStillAsync();
            ShowPlayerVideoIfReady();
            if (ShouldShowWebViewSurface())
                ShowVideoWindows();
        }
    }

    // Plays a shared song at the place where the friend is, and continues with the friend's playlist when it can be opened.
    private async Task JoinSongAsync(LeafProtocolParseResult link)
    {
        var generation = ++joinGeneration;
        var videoId = YoutubeUrlHelper.ReadVideoId(link.TargetUrl);
        await WaitForPlayerAsync();
        if (generation != joinGeneration) return;
        var track = await OpenSharedListAsync(YoutubeUrlHelper.SharedListUrl(link.TargetUrl), videoId);
        if (generation != joinGeneration) return;
        if (track is not null)
            await OpenCardAsync(track.Href, track.Title, track.Subtitle, track.ThumbnailUrl, fromPlaylist: true);
        else
            await OpenCardAsync(MusicUrl.Watch + videoId);
        await CatchUpAsync(link, videoId, generation);
    }

    // The song in its playlist or album. Null when the playlist is private or does not have the song, and then only the song is played.
    private async Task<CatalogTrack?> OpenSharedListAsync(string url, string videoId)
    {
        if (url.Length == 0) return null;
        var section = YoutubeUrlHelper.SectionForUrl(url);
        var cacheKey = CacheKeyFor(section, url);
        try
        {
            if (!pageCacheService.TryGet(cacheKey, out var page, out _) || page.Tracks.Count == 0)
            {
                page = await innerTubeCatalog.LoadPageAsync(url);
                if (page.Tracks.Count == 0) return null;
                pageCacheService.Set(cacheKey, page);
            }
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("shared playlist", exception);
            return null;
        }
        await OpenNativePageAsync(section, url, pushHistory: true);
        // A long playlist comes in parts, and the song can be in a later one.
        for (var part = 0; part < MaxSharedPlaylistParts; part++)
        {
            if (currentPage is not { } opened || currentUrl != url) return null;
            if (opened.Tracks.Find(track => YoutubeUrlHelper.ReadVideoId(track.Href) == videoId) is { } found) return found;
            var token = opened.NextToken;
            await LoadMoreAsync(token);
            if (opened.NextToken == token) return null;
        }
        return null;
    }

    // The song is moved once it really plays, because only then its length is known and the loading is over. The second time makes up for the wait after the first.
    private async Task CatchUpAsync(LeafProtocolParseResult link, string videoId, int generation)
    {
        var moves = 0;
        for (var attempt = 0; attempt < CatchUpAttempts && moves < MaxCatchUpMoves; attempt++)
        {
            await Task.Delay(CatchUpDelayMs);
            if (generation != joinGeneration || playerService is null) return;
            var playing = await playerService.ReadNowPlayingAsync();
            // Another song was picked, or this one is not there yet.
            if (playing is null || playing.VideoId != videoId || playing.IsPaused || playing.IsWaiting || playing.DurationSeconds <= 0) continue;
            var target = link.PositionAt(DateTimeOffset.UtcNow);
            // An old link: the friend's song is over by now.
            if (target >= playing.DurationSeconds) target = 0;
            var isMoving = link.StartedAt is not null && target > 0;
            var difference = target - playing.PositionSeconds;
            // A fixed place only has to be reached once.
            if (isMoving ? Math.Abs(difference) < CloseEnoughSeconds : moves > 0 || difference < CloseEnoughSeconds) return;
            moves++;
            await playerService.SeekToSecondsAsync(target);
        }
    }

    private const int MaxSharedPlaylistParts = 10;
    private const int CatchUpAttempts = 20;
    private const int CatchUpDelayMs = 400;
    private const int MaxCatchUpMoves = 2;
    private const double CloseEnoughSeconds = 1;

    public void ShowFromTray()
    {
        var hwnd = WindowInterop.GetHwnd(this);
        // Only when minimized, because it would also make a maximized window small.
        WindowInterop.ShowWindow(hwnd, WindowInterop.IsIconic(hwnd) ? WindowInterop.SwRestore : WindowInterop.SwShow);
        Activate();
    }

    private void ShowTrayMenu()
    {
        if (trayMenu is null)
        {
            trayMenu = new UI.TrayMenuWindow();
            trayMenu.OpenRequested += ShowFromTray;
            trayMenu.ExitRequested += QuitApp;
        }
        trayMenu.ShowAtMouse(settingsService.Settings.Window.FontFamily);
    }

    private void CloseTrayMenu()
    {
        if (trayMenu is not { } menu) return;
        trayMenu = null;
        menu.OpenRequested -= ShowFromTray;
        menu.ExitRequested -= QuitApp;
        menu.Close();
    }

    private void HideToTray()
    {
        videoCornerOverlay.Hide();
        WindowInterop.ShowWindow(WindowInterop.GetHwnd(this), WindowInterop.SwHide);
        _ = FreeUnusedAsync();
    }

    private void QuitApp()
    {
        App.IsQuitting = true;
        taskbarPlayer.Close();
        if (lastNowPlaying is not null) lastNowPlaying.PositionSeconds = playbackClock.PositionSeconds;
        lastPlayedStore.Track(lastNowPlaying);
        trayService?.Dispose();
        CloseTrayMenu();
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
        positionTimer.Stop();
        resyncTimer.Stop();
        motionTimer.Stop();
        keepAliveTimer?.Stop();
        lastDiscordPresenceKey = "";
        webViewHideTimer?.Stop();
        videoLayoutTimer?.Stop();
        trayService?.Dispose();
        CloseTrayMenu();
        discordService?.Dispose();
        mediaControlsService?.Dispose();
        videoCornerOverlay.Dispose();
        themeFileWatcher.Dispose();
        taskbarPlayer.Close();
        UnsubscribeAll();
    }

    private void OnHomeClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(OpenHomeAsync);
    private void OnExploreClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(OpenExploreAsync);
    private void OnLibraryClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(OpenLibraryAsync);
    private void OnSettingsClicked(object sender, RoutedEventArgs e) => _ = LeaveLoginThenAsync(OpenSettingsAsync);

    private Task OpenHomeAsync() => OpenNativePageAsync(PageKind.Home, MusicUrl.Home, pushHistory: true);

    private Task OpenExploreAsync() => OpenNativePageAsync(PageKind.Explore, ExploreUrl, pushHistory: true);

    private async Task OpenLibraryAsync()
    {
        if (!await EnsureLoggedInAsync()) return;
        await OpenNativePageAsync(PageKind.Library, LibraryUrlForTab(libraryTab), pushHistory: true);
    }

    private Task OpenSettingsAsync()
    {
        SetWebViewHostMode(WebViewHostMode.Hidden);
        if (currentSection != PageKind.Settings)
        {
            settingsReturnSection = currentSection == PageKind.Player ? playerReturnSection : currentSection;
            settingsReturnUrl = currentSection == PageKind.Player ? playerReturnUrl : currentUrl;
            history.Push(new NativeRoute { Section = settingsReturnSection, Url = settingsReturnUrl });
        }
        currentSection = PageKind.Settings;
        UpdateRailIcons();
        isPlayerPageVisible = false;
        NativePageScrollViewer.Visibility = Visibility.Collapsed;
        PlayerPageHost.Visibility = Visibility.Collapsed;
        SettingsOverlay.Visibility = Visibility.Visible;
        UpdateMotion();
        ShowPicturePreviews();
        MotionHelper.DropIn(SettingsOverlay, 0);
        return Task.CompletedTask;
    }

    private void HideSettings()
    {
        SettingsOverlay.Visibility = Visibility.Collapsed;
        // They are loaded again the next time the settings are opened.
        HomePicturePreview.Background = null;
        ChannelPicturePreview.Background = null;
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
    private async void OnAccountClicked(object sender, RoutedEventArgs e)
    {
        if (!IsLoggedIn)
        {
            await ShowLoginAsync();
            return;
        }
        await LoadAccountAsync();
        profileTab = PageTab.All;
        await LeaveLoginThenAsync(OpenOwnPageAsync);
    }

    private Task OpenOwnPageAsync() => OpenNativePageAsync(PageKind.Profile, account.PageUrl, pushHistory: true);

    private void OnChangeChannelClicked(object sender, RoutedEventArgs e)
    {
        ConfirmFlyout.Show(ChangeChannelRailButton, "switch channel?", "you can pick another one (´• ω •`)", "switch", settingsService.Settings.Window.FontFamily, SwitchAsync,
            keepText: "stay", placement: Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Right, isDanger: false);

        // The question closes at once. It does not wait for the window of the channels.
        Task<string?> SwitchAsync()
        {
            _ = ShowLoginAsync(isChangingChannel: true);
            return Task.FromResult<string?>(null);
        }
    }

    private void OnLogOutClicked(object sender, RoutedEventArgs e)
    {
        ConfirmFlyout.Show(LogOutRailButton, "log out?", "you will have to log in again (´;ω;`)", "log out", settingsService.Settings.Window.FontFamily, StartLogOutAsync,
            keepText: "stay", placement: Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Right);

        Task<string?> StartLogOutAsync()
        {
            LogOut();
            return Task.FromResult<string?>(null);
        }
    }

    private async void LogOut()
    {
        if (YoutubeWebView.CoreWebView2 is not { } core) return;
        // First, so the account is not read again from the old page, and the buttons are gone at once.
        isAccountPageReloading = true;
        innerTubeClient.Session = AccountSession.Default;
        ClearAccount();
        UpdateAccountRailVisibility();
        await AccountSession.SignOutAsync(core);
        history.Clear();
        pageCacheService.InvalidateAll();
        core.Reload();
        await LeaveLoginThenAsync(ReloadHomeAsync);
    }

    private Task ReloadHomeAsync() => OpenNativePageAsync(PageKind.Home, MusicUrl.Home, pushHistory: false, forceRefresh: true);

    private void OnShareClicked(object sender, RoutedEventArgs e)
    {
        if (lastNowPlaying?.VideoId is { Length: > 0 } videoId) ShowShareMenu(ShareButton, videoId);
        else ShowNote(ShareButton, "play a song first");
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
            HideSettings();
            NativePageScrollViewer.Visibility = Visibility.Visible;
            await OpenNativePageAsync(settingsReturnSection, settingsReturnUrl, pushHistory: false);
            return;
        }
        if (history.Count == 0)
        {
            await OpenNativePageAsync(PageKind.Home, MusicUrl.Home, pushHistory: false);
            return;
        }
        var previous = history.Pop();
        if (previous.Section == PageKind.Player)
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
        searchTab = PageTab.All;
        _ = LeaveLoginThenAsync(OpenSearchAsync);

        Task OpenSearchAsync() => OpenNativePageAsync(PageKind.Search, MusicUrl.Search + Uri.EscapeDataString(query), pushHistory: true);
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchBox.FocusState == FocusState.Unfocused) return;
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

    private async void OnPlayerPreviewClicked(object sender, RoutedEventArgs e)
    {
        if (isPlayerPageVisible) await HidePlayerPageAsync();
        else await ShowPlayerPageAsync();
    }

    private async Task HidePlayerPageAsync()
    {
        if (!isPlayerPageVisible || isPlayerRevealAnimating) return;
        await RunPlayerRevealAsync("player close", SwitchToCatalogPageAsync);
        if (history.Count > 0 && history.Peek().Section == playerReturnSection)
            history.Pop();
    }

    private async Task SwitchToCatalogPageAsync()
    {
        isPlayerPageVisible = false;
        lastAppliedVideoSurface = null;
        isVideoSurfaceReady = false;
        isPlayerVideoShown = false;
        SetWebViewHostMode(WebViewHostMode.Hidden);
        PlayerPageHost.Visibility = Visibility.Collapsed;
        NativePageScrollViewer.Visibility = Visibility.Visible;
        currentSection = playerReturnSection;
        UpdateRailIcons();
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

    private async void OnPlaylistSaveClicked(object sender, RoutedEventArgs e) => await ToggleSavedAsync((Button)sender);

    private async Task ToggleSavedAsync(Button button)
    {
        if (currentPage is not { } page || !IsLoggedIn && !await EnsureLoggedInAsync()) return;
        var playlistId = page.PlaylistId.Length > 0 ? page.PlaylistId : YoutubeUrlHelper.ReadPlaylistId(page.Href);
        var card = new HomeCard { Title = page.Title, Subtitle = page.Subtitle, ThumbnailUrl = page.ThumbnailUrl };
        // Another page can be open when the answer comes.
        var cacheKey = CacheKeyFor(currentSection, page.RequestedHref);
        if (await SetListSavedAsync(button, playlistId, card, !page.IsSaved, Show)) pageCacheService.Set(cacheKey, page);

        void Show(bool isSaved)
        {
            page.IsSaved = page.IsLiked = isSaved;
            NativePageRenderer.ShowSaved(button, isSaved);
        }
    }

    private async void OnProfileSubscribeClicked(object sender, RoutedEventArgs e)
    {
        if (currentPage is not { } page || sender is not Button button || !IsLoggedIn && !await EnsureLoggedInAsync()) return;
        if (page.ChannelId.Length == 0) return;
        var cacheKey = CacheKeyFor(currentSection, page.RequestedHref);
        if (!await SwitchAsync(button, "subscribe " + page.ChannelId, !page.IsSubscribed, Show, SubscribeAsync)) return;
        pageCacheService.Set(cacheKey, page);
        pageCacheService.Invalidate(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Artists)));

        void Show(bool isSubscribed)
        {
            page.IsSubscribed = isSubscribed;
            NativePageRenderer.ShowSubscribed(button, isSubscribed);
        }

        async Task<string?> SubscribeAsync(bool isSubscribed)
        {
            await accountActions.SetSubscribedAsync(page.ChannelId, isSubscribed);
            return null;
        }
    }

    // Shows the new state at once. When YouTube does not accept it, shows the old one again and says so at the button.
    // The button must stay on meanwhile. Otherwise it does not notice that the mouse leaves, and keeps its hover color.
    private async Task<bool> SwitchAsync(Button button, string key, bool isOn, Action<bool> show, Func<bool, Task<string?>> sendAsync)
    {
        var refusal = await accountSwitches.SetAsync(key, isOn, show, TrySendAsync);
        if (refusal is null) return true;
        if (button.IsLoaded) ShowNote(button, refusal);
        return false;

        async Task<string?> TrySendAsync(bool isSent)
        {
            try
            {
                return await sendAsync(isSent);
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("account action", exception);
                return "youtube did not accept this";
            }
        }
    }

    private async Task<bool> EnsureLoggedInAsync()
    {
        await RefreshAccountAsync();
        if (IsLoggedIn) return true;
        await ShowLoginAsync();
        return false;
    }

    private async void OnProfileTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab } || currentPage is not { } page) return;
        if (nativePageRenderer.ProfileBody is not { IsLoaded: true } body) return;
        profileTab = tab;
        nativePageRenderer.ShowOpenProfileTab(tab);
        await MotionHelper.ListOutAsync(body);
        // Another tab or page was opened meanwhile.
        if (profileTab != tab || !ReferenceEquals(nativePageRenderer.ProfileBody, body)) return;
        // When the header was scrolled away, the new list starts right below the floating tabs.
        var top = body.TransformToVisual(NativePageContent).TransformPoint(default).Y;
        var offset = Math.Min(NativePageScrollViewer.VerticalOffset, top - NativePageRenderer.FloatingTabsHeight);
        // A short list would scroll the header back in otherwise.
        body.MinHeight = offset > 0 ? Math.Max(0, offset + NativePageScrollViewer.ViewportHeight - top - NativePageContent.Padding.Bottom) : 0;
        nativePageRenderer.DrawProfileBody(tab);
        FontHelper.Apply(body, settingsService.Settings.Window.FontFamily);
        NativePageScrollViewer.UpdateLayout();
        pageScroll.JumpTo(offset);
        MotionHelper.ListIn(body);
        LoadMoreNearPageEnd();
    }

    private async void OnLibraryTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab }) return;
        libraryTab = tab;
        await OpenNativePageAsync(PageKind.Library, LibraryUrlForTab(tab), pushHistory: true, forceRefresh: false);
    }

    private async void OnSearchTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab }) return;
        searchTab = tab;
        await OpenNativePageAsync(PageKind.Search, currentUrl, pushHistory: false);
    }

    private void UpdateInnerTubeDump()
    {
        if (InnerTubeDumpText is null) return;
        InnerTubeDumpText.Text = innerTubeClient.RequestCount + " requests to youtube since the start\n" + innerTubeClient.LastEndpoint + " " + innerTubeClient.LastRequestId
            + " · " + innerTubeClient.LastByteCount + " bytes\n"
            + innerTubeClient.LastJsonPreview;
    }

    private static string LibraryUrlForTab(string tab) => tab switch
    {
        PageTab.Songs or PageTab.Albums or PageTab.Artists => MusicUrl.Library + tab,
        _ => MusicUrl.Library + PageTab.Playlists,
    };

    private string CacheKeyFor(string section, string url) =>
        section + ":v21:" + YoutubeUrlHelper.Normalize(url) + (string.Equals(section, PageKind.Search, StringComparison.OrdinalIgnoreCase) ? ":" + searchTab : "");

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

    private static bool HasContent(CatalogPage page) =>
        page.Shelves.Any(shelf => shelf.Cards.Count > 0)
        || page.Tracks.Count > 0
        || (string.Equals(page.Kind, PageKind.Profile, StringComparison.OrdinalIgnoreCase)
            && (!string.IsNullOrWhiteSpace(page.Title) || !string.IsNullOrWhiteSpace(page.AvatarUrl) || !string.IsNullOrWhiteSpace(page.BannerUrl)));

    private static bool HasPlayableCards(CatalogPage page)
    {
        if (page.Kind is not PageKind.Detail and not PageKind.Library and not PageKind.Search) return true;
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
            await OpenNativePageAsync(PageKind.Profile, match.ChannelHref, pushHistory: true);
    }

    private static string SwitchBrushKey(bool isOn) => isOn ? "LeafAccentBrush" : "LeafButtonInactiveBrush";

    private void ShowRepeatMode()
    {
        var mode = settingsService.Settings.YoutubeMusic.RepeatMode;
        LoopIcon.Icon = mode.IconName();
        LoopIcon.BrushKey = SwitchBrushKey(mode != RepeatMode.Off);
    }

    private void OnLoopClicked(object sender, RoutedEventArgs e)
    {
        var settings = settingsService.Settings.YoutubeMusic;
        settings.RepeatMode = settings.RepeatMode.Next();
        ShowRepeatMode();
        settingsService.Save();
    }
    private async void OnMuteClicked(object sender, RoutedEventArgs e) => await ToggleMuteAsync();

    private async Task ToggleMuteAsync()
    {
        if (playerService is null) return;
        var nextMuted = !playerService.LastMuted;
        await playerService.SetMutedAsync(nextMuted);
        MuteIcon.Icon = nextMuted ? "unmute" : "mute";
        taskbarPlayer.ShowState(PlayPauseIcon.Icon, MuteIcon.Icon);
        settingsService.Settings.YoutubeMusic.IsMuted = nextMuted;
        settingsService.Save();
    }
    private void OnProgressPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        playerBarController.BeginSeek(ProgressHitHost, e, ProgressSlider, DrawWaveBars);
        ShowPosition();
        UpdateSeekTooltip(ProgressSlider.Value);
    }

    private void OnProgressPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        playerBarController.MoveSeek(ProgressHitHost, e, ProgressSlider, DrawWaveBars, UpdateSeekTooltip);
        if (playerBarController.IsSeeking)
            ShowPosition();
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
        if (!playerBarController.IsSeeking) return;
        playbackClock.MoveTo(ProgressSlider.Value * playbackClock.DurationSeconds);
        if (songToResume is not null) songToResume.PositionSeconds = playbackClock.PositionSeconds;
        await playerBarController.FinishSeekAsync(ProgressHitHost, e, ProgressSlider, playerService, DrawWaveBars);
        UpdatePositionTimer();
    }

    private async Task RefreshAccountAsync()
    {
        if (isAccountPageReloading) return;
        var session = await AccountSession.ReadAsync(YoutubeWebView);
        if (session is null || isAccountPageReloading) return;
        if (session != innerTubeClient.Session)
        {
            // Pages loaded until now used the first account of the list. Load them again when it is another one.
            var isOtherAccount = session.IsLoggedIn && (session.Index != innerTubeClient.Session.Index || session.PageId != innerTubeClient.Session.PageId);
            innerTubeClient.Session = session;
            if (!session.IsLoggedIn || isOtherAccount) ClearAccount();
            UpdateAccountRailVisibility();
            if (isOtherAccount)
            {
                pageCacheService.InvalidateAll();
                if (!isPlayerPageVisible && !isLoginVisible && SettingsOverlay.Visibility != Visibility.Visible)
                    await OpenNativePageAsync(currentSection, currentUrl, pushHistory: false, forceRefresh: true);
            }
        }
        if (session.IsLoggedIn) await LoadAccountAsync();
    }

    // Gets the name, the picture and the playlists, once per start and only when the saved ones are too old.
    // A failure is tried again with the next loaded page, not every few seconds.
    private async Task LoadAccountAsync()
    {
        if (isAccountRequested) return;
        isAccountRequested = true;
        try
        {
            var session = innerTubeClient.Session;
            if (!savedLibrary.TryUseSaved(session, TimeSpan.FromMinutes(settingsService.Settings.Developer.PageCacheStaleMinutes)))
            {
                var library = LoadLibraryPlaylistsAsync();
                var loaded = await innerTubeCatalog.LoadAccountAsync();
                loaded = loaded with { BannerUrl = loaded.ChannelId.Length > 0 ? await LoadBannerAsync(loaded.PageUrl) : "" };
                var playlists = await library;
                if (session != innerTubeClient.Session) return;
                account = loaded;
                if (playlists is not null) savedLibrary.Replace(session, loaded, playlists);
            }
            else account = savedLibrary.Account;
            RefreshPlaylistIcon();
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("account", exception);
            return;
        }

        if (account.Name.Length > 0 && currentPage?.Kind == PageKind.Home && !isPlayerPageVisible && !isLoginVisible && SettingsOverlay.Visibility != Visibility.Visible)
            await ShowCatalogPageAsync(currentPage, animate: false);
        var avatarUrl = account.AvatarUrl;
        if (avatarUrl.Length == 0) return;
        var bitmap = await ImageCache.GetAsync(avatarUrl, DispatcherQueue, ImageCache.SizeFor(AccountAvatar.Height));
        if (bitmap is null || avatarUrl != account.AvatarUrl) return;
        AccountAvatar.Background = new ImageBrush { ImageSource = bitmap, Stretch = Stretch.UniformToFill };
        AccountAvatar.Visibility = Visibility.Visible;
        AccountFallbackIcon.Visibility = Visibility.Collapsed;
    }

    // Null when it failed. The name and picture are still shown then.
    private async Task<List<HomeCard>?> LoadLibraryPlaylistsAsync()
    {
        var session = innerTubeClient.Session;
        try
        {
            var (page, playlists) = await innerTubeCatalog.LoadLibraryPlaylistsAsync();
            if (session == innerTubeClient.Session && HasContent(page)) pageCacheService.Set(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)), page);
            return playlists;
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("library playlists", exception);
            return null;
        }
    }

    private async Task<string> LoadBannerAsync(string channelUrl)
    {
        try
        {
            var cacheKey = CacheKeyFor(PageKind.Profile, channelUrl);
            // It hardly ever changes, so an old copy is good enough. Opening the channel gets a new one.
            if (pageCacheService.TryGet(cacheKey, out var saved, out _) && HasContent(saved)) return saved.BannerUrl;
            var page = await innerTubeCatalog.LoadPageAsync(channelUrl);
            if (HasContent(page)) pageCacheService.Set(cacheKey, page);
            return page.BannerUrl;
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("banner", exception);
            return "";
        }
    }

    private void ClearAccount()
    {
        account = AccountInfo.None;
        savedLibrary.Clear();
        songLikes.Clear();
        savedSongs.Clear();
        songChanges.Clear();
        shownSongVideoId = "";
        playlistSongs.Clear();
        isAccountRequested = false;
        AccountAvatar.Visibility = Visibility.Collapsed;
        AccountFallbackIcon.Visibility = Visibility.Visible;
    }

    private void UpdateRailIcons()
    {
        foreach (var (icon, section) in new[] { (HomeRailIcon, PageKind.Home), (ExploreRailIcon, PageKind.Explore), (LibraryRailIcon, PageKind.Library), (SettingsRailIcon, PageKind.Settings) })
            icon.BrushKey = currentSection == section ? "LeafAccentBrush" : "LeafButtonBrush";
    }

    private void UpdateAccountRailVisibility()
    {
        LibraryRailButton.Visibility = AccountActions.Visibility = IsLoggedIn ? Visibility.Visible : Visibility.Collapsed;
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
            SaveVolume);
    }

    private void SaveVolume(double level)
    {
        settingsService.Settings.YoutubeMusic.VolumeLevel = level;
        settingsService.Save();
    }

    private async void OnVolumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (playerBarController.IsSyncing || playerService is null) return;
        if (!ReferenceEquals(sender, SettingsVolumeSlider)) return;
        playerBarController.IsSyncing = true;
        VolumeSlider.Value = e.NewValue;
        SettingsVolumeSlider.Value = e.NewValue;
        playerBarController.IsSyncing = false;
        DrawWaveBars();
        await playerService.SetVolumeAsync(e.NewValue);
        settingsService.Settings.YoutubeMusic.VolumeLevel = e.NewValue;
        settingsService.Save();
    }
    // Tells plugins which button, switch or dropdown was pressed. Other places are not worth an event.
    private void OnAnythingPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!isWebViewReady || !e.GetCurrentPoint(null).Properties.IsLeftButtonPressed) return;
        for (var element = e.OriginalSource as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            var control = element switch
            {
                Microsoft.UI.Xaml.Controls.Primitives.ButtonBase => "button",
                ToggleSwitch => "switch",
                ComboBox => "dropdown",
                _ => "",
            };
            if (control.Length == 0) continue;
            _ = pluginHost.NotifyNativeEventAsync("click", JsonSerializer.Serialize(new { control, name = ((FrameworkElement)element).Name }));
            return;
        }
    }

    private void RenderPluginList()
    {
        pluginListCleanup.Run();
        PluginListHost.Children.Clear();
        var themes = ThemeCatalog.List();
        foreach (var plugin in pluginHost.Plugins)
        {
            // The template for new themes does nothing on its own, so it needs no switch.
            if (ThemeCatalog.IsSame(plugin.Id, ThemeCatalog.TemplateId)) continue;
            if (themes.Any(theme => ThemeCatalog.IsSame(theme.Id, plugin.Id)))
                continue;
            if (HoverMotionRegistry.List().Any(motion => string.Equals(motion.Id, plugin.Id, StringComparison.OrdinalIgnoreCase)))
                continue;
            var toggle = new ToggleSwitch
            {
                Tag = plugin,
                Header = plugin.Name,
                IsOn = plugin.IsEnabled,
                OnContent = "on",
                OffContent = "off",
            };
            toggle.Toggled += OnPluginToggled;
            pluginListCleanup.Add(Unsubscribe);
            PluginListHost.Children.Add(toggle);

            void Unsubscribe() => toggle.Toggled -= OnPluginToggled;
        }
    }

    private void OnPluginToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: ILeafPlugin plugin } toggle) return;
        plugin.SetEnabled(toggle.IsOn);
        if (plugin.Id == "discord")
        {
            ShowDiscordTab(toggle.IsOn);
            settingsService.Settings.DiscordRichPresence.IsEnabledByDefault = toggle.IsOn;
            settingsService.Save();
            lastDiscordPresenceKey = "";
            _ = UpdateDiscordPresenceIfChangedAsync(lastNowPlaying);
        }
        else if (plugin.Id == TaskbarPlayerPlugin.PluginId)
        {
            settingsService.Settings.Window.IsTaskbarPlayerEnabled = toggle.IsOn;
            settingsService.Save();
        }
    }

    private void RenderLookLists()
    {
        lookListsCleanup.Run();
        ThemeListHost.Children.Clear();
        foreach (var theme in ThemeCatalog.List())
            ThemeListHost.Children.Add(CreateThemeCircle(theme, LookCircleSize, lookListsCleanup));
        ThemeListHost.Children.Add(CreateNewThemeButton());

        RenderAcrylicCards();

        FontListHost.Children.Clear();
        foreach (var fontName in FontHelper.Options)
        {
            if (FontListHost.Children.Count > 0)
                FontListHost.Children.Add(new LeafIcon { Icon = LeafIcon.HandleIcon, IconSize = 12, BrushKey = "LeafAccentBrush", VerticalAlignment = VerticalAlignment.Center });
            FontListHost.Children.Add(CreateFontSample(fontName));
        }

        HoverMotionRegistry.Reload();
        HoverMotionListHost.Children.Clear();
        foreach (var motion in HoverMotionRegistry.List())
            HoverMotionListHost.Children.Add(CreateHoverPreview(motion));

        RenderHandleList();
    }

    private void RenderAcrylicCards()
    {
        acrylicListCleanup.Run();
        AcrylicListHost.Children.Clear();
        foreach (var isAcrylic in new[] { false, true })
            AcrylicListHost.Children.Add(CreateAcrylicCard(isAcrylic));
    }

    private Button CreateAcrylicCard(bool isAcrylic)
    {
        var button = CreatePreviewCard(
            isAcrylic ? CreateAcrylicSample() : GetThemeBrush("LeafBackgroundBrush"),
            isAcrylic ? "acrylic" : "solid",
            settingsService.Settings.Window.IsAcrylicEnabled == isAcrylic,
            HoverMotionRegistry.Current,
            acrylicListCleanup,
            hasLine: true);
        button.Tag = isAcrylic;
        acrylicListCleanup.Click(button, OnAcrylicChoiceClicked);
        return button;
    }

    // The background color with something soft shining through.
    private static LinearGradientBrush CreateAcrylicSample()
    {
        var background = ThemeService.GetColor("LeafBackgroundBrush");
        var accent = ThemeService.GetColor("LeafAccentBrush");
        return new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Offset = 0, Color = Mix(0.6) },
                new GradientStop { Offset = 0.55, Color = Mix(0.1) },
                new GradientStop { Offset = 1, Color = Mix(0.4) },
            },
        };

        Windows.UI.Color Mix(double amount)
        {
            return Windows.UI.Color.FromArgb(255, Blend(background.R, accent.R), Blend(background.G, accent.G), Blend(background.B, accent.B));

            byte Blend(byte from, byte to) => (byte)Math.Round(from + (to - from) * amount);
        }
    }

    private const double LookCircleSize = 44;

    private Button CreateNewThemeButton()
    {
        var button = CreateLookCircle(new Border
        {
            Background = GetThemeBrush("LeafSurfaceBrush"),
            BorderBrush = GetThemeBrush("LeafBorderBrush"),
            BorderThickness = new Thickness(2),
            Child = new FontIcon { Glyph = "\uE710", FontSize = 16, Foreground = GetThemeBrush("LeafTextBrush") },
        }, "new theme", LookCircleSize, lookListsCleanup);
        lookListsCleanup.Click(button, OnNewThemeClicked);
        return button;
    }

    private Button CreateThemeCircle(ThemeChoice theme, double size, EventCleanup cleanup)
    {
        var isSelected = ThemeCatalog.IsSame(ThemeService.Current.Id, theme.Id);
        var (background, accent) = ThemeService.ReadPreview(theme);
        var button = CreateLookCircle(new Border
        {
            Background = new SolidColorBrush(background),
            BorderBrush = new SolidColorBrush(accent),
            BorderThickness = new Thickness(isSelected ? Math.Round(size / 9) : 2),
        }, theme.Name, size, cleanup);
        button.Tag = theme.Id;
        cleanup.Click(button, OnThemeChoiceClicked);
        return button;
    }

    private static Button CreateLookCircle(Border circle, string name, double size, EventCleanup cleanup)
    {
        circle.Width = size;
        circle.Height = size;
        circle.CornerRadius = new CornerRadius(size / 2);
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafCardButtonStyle"],
            Content = circle,
        };
        ToolTipService.SetToolTip(button, name);
        MotionHelper.LiftOnHover(button, cleanup);
        return button;
    }

    private Button CreateFontSample(string fontName)
    {
        var isSelected = string.Equals(settingsService.Settings.Window.FontFamily, fontName, StringComparison.OrdinalIgnoreCase);
        var button = new Button
        {
            Tag = new FontSample(fontName),
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = double.NaN,
            Content = new TextBlock
            {
                Text = "leaftube",
                FontSize = 18,
                FontFamily = FontHelper.Resolve(fontName),
                Foreground = GetThemeBrush("LeafTextBrush"),
                Opacity = isSelected ? 1 : 0.55,
                Margin = new Thickness(12, 0, 12, 0),
            },
        };
        ToolTipService.SetToolTip(button, fontName.ToLowerInvariant());
        lookListsCleanup.Click(button, OnFontChoiceClicked);
        return button;
    }

    private Button CreateHoverPreview(HoverMotionProfile motion)
    {
        var button = CreatePreviewCard(
            new ImageBrush { ImageSource = new BitmapImage(new Uri(DefaultCoverPath)), Stretch = Stretch.UniformToFill },
            motion.Name,
            string.Equals(HoverMotionRegistry.Current.Id, motion.Id, StringComparison.OrdinalIgnoreCase),
            motion,
            lookListsCleanup);
        button.Tag = motion.Id;
        lookListsCleanup.Click(button, OnHoverMotionChoiceClicked);
        return button;
    }

    // A box with a name below. The line keeps a box visible that has the color of the page.
    private Button CreatePreviewCard(Brush background, string name, bool isSelected, HoverMotionProfile motion, EventCleanup cleanup, bool hasLine = false)
    {
        const double size = 96;
        var card = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(16),
            Background = background,
            BorderBrush = GetThemeBrush(isSelected ? "LeafAccentBrush" : "LeafBorderBrush"),
            BorderThickness = new Thickness(isSelected ? 3 : hasLine ? 1 : 0),
        };
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafCardButtonStyle"],
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    card,
                    new TextBlock
                    {
                        Text = name,
                        FontSize = 12,
                        Foreground = GetThemeBrush("LeafTextBrush"),
                        Opacity = isSelected ? 1 : 0.55,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                },
            },
        };
        MotionHelper.PrepareHover(card);
        cleanup.Hover(button, OnEntered, OnExited);
        return button;

        void OnEntered(object sender, PointerRoutedEventArgs e) => MotionHelper.HoverLift(card, true, motion);
        void OnExited(object sender, PointerRoutedEventArgs e) => MotionHelper.HoverLift(card, false, motion);
    }

    private void RenderHandleList()
    {
        handleListCleanup.Run();
        HandleListHost.Children.Clear();
        foreach (var handle in SliderHandles.All)
        {
            var button = new Button
            {
                Tag = handle.Name,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = 40,
                Height = 40,
                Content = new LeafIcon
                {
                    Icon = handle.Icon,
                    IconSize = 24,
                    BrushKey = handle == SliderHandles.Current ? "LeafAccentBrush" : "LeafButtonInactiveBrush",
                },
            };
            ToolTipService.SetToolTip(button, handle.Name);
            handleListCleanup.Click(button, OnSliderHandleClicked);
            HandleListHost.Children.Add(button);
        }
    }

    private void OnSliderHandleClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string handleName }) return;
        SliderHandles.Select(handleName);
        settingsService.Settings.Window.SliderHandle = handleName;
        settingsService.Save();
        RenderHandleList();
        LeafIcon.RebuildHandles(RootGrid);
        taskbarPlayer.RebuildHandle();
    }

    private void OnHoverMotionChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string motionId }) return;
        settingsService.Settings.Window.HoverMotion = motionId;
        HoverMotionRegistry.Select(motionId);
        settingsService.Save();
        RenderLookLists();
    }

    private void OnHoverDurationChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        var window = settingsService.Settings.Window;
        window.HoverDurationMs = HoverMotionRegistry.CustomDurationMs = (int)Math.Round(HoverDurationSlider.Value * 1000);
        ShowHoverDuration();
        settingsService.Save();
    }

    private void ShowHoverDuration()
    {
        var window = settingsService.Settings.Window;
        HoverDurationText.Text = SliderText.HoverTime.Describe(window.HoverDurationMs / 1000.0);
    }

    private void OnWaveLookChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        var animation = settingsService.Settings.Animation;
        animation.WaveSpeedPercent = (int)Math.Round(WaveSpeedSlider.Value);
        animation.WaveHeightPercent = (int)Math.Round(WaveHeightSlider.Value);
        animation.WaveCountPercent = (int)Math.Round(WaveCountSlider.Value);
        ApplyWaveLook();
        DrawWaveBars();
        settingsService.Save();
    }

    // Reads the sliders, because they keep a value from the settings file within their limits.
    private void ApplyWaveLook()
    {
        waveBarRenderer.Speed = WaveSpeedSlider.Value / 100;
        waveBarRenderer.Height = WaveHeightSlider.Value / 100;
        waveBarRenderer.Count = WaveCountSlider.Value / 100;
        WaveSpeedText.Text = SliderText.Percent.Describe(WaveSpeedSlider.Value);
        WaveHeightText.Text = SliderText.Percent.Describe(WaveHeightSlider.Value);
        WaveCountText.Text = SliderText.Percent.Describe(WaveCountSlider.Value);
    }

    private async void OnNewThemeClicked(object sender, RoutedEventArgs e)
    {
        if (isThemeRevealAnimating) return;
        try
        {
            var theme = ThemeCatalog.CreateFrom(ThemeService.Current);
            await ToggleThemeAsync(theme.Id);
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{theme.CssPath}\"")?.Dispose();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            ErrorLog.Write("new theme", exception);
        }
    }

    private void OnThemeFileSaved()
    {
        if (isThemeRevealAnimating) return;
        ApplyTheme(settingsService.Settings.Window.Theme);
        RenderLookLists();
        FontHelper.Apply(RootGrid, settingsService.Settings.Window.FontFamily);
    }

    private async void OnThemeChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string themeId }) return;
        if (string.Equals(themeId, settingsService.Settings.Window.Theme, StringComparison.OrdinalIgnoreCase)) return;
        await ToggleThemeAsync(themeId);
    }

    private void OnAcrylicChoiceClicked(object sender, RoutedEventArgs e)
    {
        var window = settingsService.Settings.Window;
        if (isThemeRevealAnimating || sender is not Button { Tag: bool isAcrylic } || isAcrylic == window.IsAcrylicEnabled) return;
        window.IsAcrylicEnabled = isAcrylic;
        settingsService.Save();
        ApplyTheme(window.Theme);
        RenderAcrylicCards();
        FontHelper.Apply(AcrylicListHost, window.FontFamily);
    }

    private void OnFontChoiceClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: FontSample sample }) return;
        ApplyFont(sample.FontName);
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

    private void OnSettingsTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tab })
            ShowSettingsTab(tab);
    }

    private void ShowSettingsTab(string tab)
    {
        (string Name, Button Button, StackPanel Panel)[] tabs =
        [
            ("look", SettingsLookTab, SettingsLookPanel),
            ("home", SettingsHomeTab, SettingsHomePanel),
            ("player", SettingsPlayerTab, SettingsPlayerPanel),
            ("plugins", SettingsPluginsTab, SettingsPluginsPanel),
            ("discord", SettingsDiscordTab, SettingsDiscordPanel),
            ("developer", SettingsDeveloperTab, SettingsDeveloperPanel),
        ];
        foreach (var (name, button, panel) in tabs)
        {
            panel.Visibility = name == tab ? Visibility.Visible : Visibility.Collapsed;
            button.Opacity = name == tab ? 1 : 0.55;
        }
        DrawWaveBars();
    }

    private void OnGreetingLostFocus(object sender, RoutedEventArgs e)
    {
        settingsService.Settings.Home.GreetingTemplate = string.IsNullOrWhiteSpace(GreetingBox.Text) ? "haii {user} (´꒳`)" : GreetingBox.Text.Trim();
        settingsService.Save();
    }

    private void OnPageTextsLostFocus(object sender, RoutedEventArgs e)
    {
        var home = settingsService.Settings.Home;
        home.EmptyText = EmptyTextBox.Text = string.IsNullOrWhiteSpace(EmptyTextBox.Text) ? HomeSettings.DefaultEmptyText : EmptyTextBox.Text.Trim();
        home.ErrorText = ErrorTextBox.Text = string.IsNullOrWhiteSpace(ErrorTextBox.Text) ? HomeSettings.DefaultErrorText : ErrorTextBox.Text.Trim();
        settingsService.Save();
    }

    private void OnShowHomePlaylistsToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Home.ShowHomePlaylists = ShowHomePlaylistsToggle.IsOn;
        settingsService.Save();
    }

    private void OnShowRecommendationsToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Home.ShowRecommendations = ShowRecommendationsToggle.IsOn;
        settingsService.Save();
        innerTubeCatalog.IsHomeShown = ShowRecommendationsToggle.IsOn;
        // It has other recommendations now.
        pageCacheService.Invalidate(CacheKeyFor(PageKind.Explore, ExploreUrl));
    }

    private const string ExploreUrl = MusicUrl.Explore;

    private const string HomePictureHint = "the picture at the top of home. the app keeps its own copy, so you can move or delete the file.";

    private bool IsOwnPictureShown => settingsService.Settings.Home.IsOwnPictureShown && HomePicture.Exists;

    private async void OnOwnPictureToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        if (OwnPictureToggle.IsOn && !HomePicture.Exists && !await PickHomePictureAsync())
        {
            OwnPictureToggle.IsOn = false;
            return;
        }
        settingsService.Settings.Home.IsOwnPictureShown = OwnPictureToggle.IsOn;
        settingsService.Save();
        ShowPicturePreviews();
    }

    private async void OnChoosePictureClicked(object sender, RoutedEventArgs e)
    {
        if (!await PickHomePictureAsync()) return;
        if (OwnPictureToggle.IsOn) ShowPicturePreviews();
        else OwnPictureToggle.IsOn = true;
    }

    // False when the user closed the window without choosing, or the file is not a picture.
    private async Task<bool> PickHomePictureAsync()
    {
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(WindowInterop.GetAppWindow(this).Id)
            {
                SuggestedStartLocation = Microsoft.Windows.Storage.Pickers.PickerLocationId.PicturesLibrary,
            };
            foreach (var type in HomePicture.FileTypes) picker.FileTypeFilter.Add(type);
            if (await picker.PickSingleFileAsync() is not { Path.Length: > 0 } file) return false;
            await HomePicture.SaveAsync(file.Path);
            HomePictureText.Text = HomePictureHint;
            return true;
        }
        catch (Exception exception)
        {
            // Windows reports files it cannot read with many different exceptions.
            ErrorLog.Write("home picture", exception);
            HomePictureText.Text = "could not open this picture. try a png or jpg.";
            return false;
        }
    }

    private void OnPictureOpacityChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Home.PictureOpacity = HomePictureOpacitySlider.Value / 100;
        settingsService.Settings.Home.ChannelPictureOpacity = ChannelPictureOpacitySlider.Value / 100;
        ShowPictureOpacity();
        settingsService.Save();
    }

    private void ShowPictureOpacity()
    {
        HomePicturePreview.Opacity = HomePictureOpacitySlider.Value / 100;
        ChannelPicturePreview.Opacity = ChannelPictureOpacitySlider.Value / 100;
        HomePictureOpacityText.Text = HomePictureOpacitySlider.Value + "%";
        ChannelPictureOpacityText.Text = ChannelPictureOpacitySlider.Value + "%";
    }

    private void ShowPicturePreviews()
    {
        HomePicturePreview.Background = CreatePreviewBrush(IsOwnPictureShown ? HomePicture.FilePath : account.BannerUrl);
        // Without an account the default cover is the example.
        ChannelPicturePreview.Background = CreatePreviewBrush(account.BannerUrl.Length > 0 ? account.BannerUrl : DefaultCoverPath);
    }

    private static ImageBrush? CreatePreviewBrush(string address)
    {
        const int width = 520;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return null;
        // Without the cache, because the file of the own picture keeps its name when the picture changes.
        var picture = new BitmapImage { DecodePixelWidth = width, CreateOptions = BitmapCreateOptions.IgnoreImageCache, UriSource = uri };
        return new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill };
    }

    private void OnAutoplaySettingsToggled(object sender, RoutedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.YoutubeMusic.IsAutoplayEnabled = AutoplaySettingsToggle.IsOn;
        settingsService.Save();
        UpdateAutoplayToggle();
    }

    // Its settings do nothing while the plugin is off.
    private void ShowDiscordTab(bool isShown) =>
        SettingsDiscordTab.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

    private const int DiscordStartTolerance = 1;

    private async Task UpdateDiscordPresenceIfChangedAsync(NowPlaying? nowPlaying)
    {
        if (discordService is null) return;
        var start = 0L;
        if (nowPlaying is not null)
        {
            nowPlaying.WatchUrl = YoutubeUrlHelper.ShareUrl(nowPlaying.VideoId, playlistQueueOwned ? queuePageUrl : "");
            // Moves when the song is sought or had to load, and then friends would join at the wrong place.
            start = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (long)nowPlaying.PositionSeconds;
            // While it loads the start moves all the time. It is sent once the song plays.
            var isLoading = nowPlaying.IsWaiting && lastDiscordPresenceKey.StartsWith(nowPlaying.WatchUrl + "|", StringComparison.Ordinal);
            if (isLoading || Math.Abs(start - lastDiscordStart) <= DiscordStartTolerance) start = lastDiscordStart;
        }
        var key = nowPlaying is null
            ? ""
            : string.Join("|", nowPlaying.WatchUrl, nowPlaying.IsPaused ? (long)nowPlaying.PositionSeconds : start, nowPlaying.Title, nowPlaying.IsPaused, nowPlaying.IsVideo, Math.Floor(nowPlaying.DurationSeconds));
        if (string.Equals(key, lastDiscordPresenceKey, StringComparison.Ordinal)) return;
        lastDiscordPresenceKey = key;
        lastDiscordStart = start;
        // Forget a refused update, so the next player check sends it again.
        if (!await discordService.UpdatePresenceAsync(nowPlaying) && lastDiscordPresenceKey == key)
            lastDiscordPresenceKey = "";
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

    private void OnResyncChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Playback.ResyncSeconds = (int)Math.Round(ResyncSlider.Value);
        ApplyResyncInterval();
        ShowPlaybackSettingTexts();
        settingsService.Save();
    }

    private void OnSongSaveIntervalChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Playback.SongSaveIntervalSeconds = (int)Math.Round(SongSaveSlider.Value);
        ShowPlaybackSettingTexts();
        settingsService.Save();
    }

    private void ShowPlaybackSettingTexts()
    {
        var playback = settingsService.Settings.Playback;
        ResyncText.Text = $"double-checks the player every {playback.ResyncSeconds} seconds, in case an event was missed.";
        SongSaveText.Text = playback.SongSaveIntervalSeconds > 0
            ? $"saves the song time every {playback.SongSaveIntervalSeconds} seconds while playing, so it survives a crash."
            : "saves the song time only on play, pause, seek and song change.";
    }

    private void ShowDeveloperSettingTexts()
    {
        var developer = settingsService.Settings.Developer;
        CacheStaleText.Text = "asks youtube again for pages and playlists older than " + SliderText.Minutes.Describe(developer.PageCacheStaleMinutes)
            + ", at most once per app start. the reload button always asks.";
        KeepAliveText.Text = $"keeps playback awake with a check every {developer.KeepAliveIntervalSeconds} seconds.";
    }

    private void OnCacheStaleChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Developer.PageCacheStaleMinutes = (int)Math.Round(CacheStaleSlider.Value);
        ShowDeveloperSettingTexts();
        pageCacheService.SetStaleMinutes(settingsService.Settings.Developer.PageCacheStaleMinutes);
        settingsService.Save();
    }

    private void OnKeepAliveChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!isWebViewReady) return;
        settingsService.Settings.Developer.KeepAliveIntervalSeconds = (int)Math.Round(KeepAliveSlider.Value);
        ShowDeveloperSettingTexts();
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
            return;
        }

        if (currentPage is null) return;
        // The cards hold the songs of the page itself, so a song that is in the playlist twice is not mixed up.
        var playlistFrom = currentPage.Tracks.IndexOf(sourceTrack);
        var playlistTo = currentPage.Tracks.IndexOf(targetTrack);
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
                RenderQueue(lastQueueTracks.ToList());
        }
        if (!nativePageRenderer.SwapPlaylistTracks(NativePageContent, playlistFrom, playlistTo))
            await ShowCatalogPageAsync(currentPage, animate: false);
        if (IsLoggedIn && currentPage.IsOwnPlaylist)
            playlistMoves = SendPlaylistMoveAsync(playlistMoves, currentPage, playlistMoved, CacheKeyFor(currentSection, currentUrl));
    }

    private async Task SendPlaylistMoveAsync(Task earlierMoves, CatalogPage page, CatalogTrack moved, string cacheKey)
    {
        // The song that follows can be in a part of the list that is not loaded yet.
        var next = NextInPlaylist(page, moved);
        await earlierMoves;
        if (next is null && page.NextToken.Length > 0)
        {
            await LoadMoreAsync(page.NextToken);
            next = NextInPlaylist(page, moved);
        }
        string? refusal = "";
        try
        {
            if (moved.SetVideoId.Length > 0 && (next is null ? page.NextToken.Length == 0 : next.SetVideoId.Length > 0))
                refusal = await playlistService.MoveAsync(YoutubeUrlHelper.ReadPlaylistId(page.Href), moved.SetVideoId, next?.SetVideoId ?? "");
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist move", exception);
        }
        if (refusal is null)
        {
            // YouTube has this order now, so the app does not need to keep its own.
            localTrackOrders.Remove(cacheKey);
            if (ReferenceEquals(currentPage, page)) playlistLocallyReordered = false;
            return;
        }
        ErrorLog.Write("playlist move refused, " + refusal, null);
        if (ReferenceEquals(currentPage, page) && NativePageRenderer.FindTrackButton(NativePageContent, moved) is { } button)
            ShowNote(button, refusal.Length > 0 ? refusal.ToLowerInvariant() : "youtube did not save this order");
    }

    private static CatalogTrack? NextInPlaylist(CatalogPage page, CatalogTrack track) =>
        page.Tracks.IndexOf(track) is var index && index >= 0 && index + 1 < page.Tracks.Count ? page.Tracks[index + 1] : null;

    private bool SwapQueueCubes(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || toIndex < 0 || fromIndex >= queueCubes.Count || toIndex >= queueCubes.Count) return false;
        var moved = queueCubes[fromIndex];
        queueCubes.RemoveAt(fromIndex);
        queueCubes.Insert(toIndex, moved);
        PlaceQueueCubes();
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

    // The corners of the web view stay square below the border. A solid page hides them, but with acrylic only the border can.
    // The square corner reaches 0.29 of the radius into the round one, and that has to fit into the border.
    private double VideoCornerRadius() => ThemeService.IsAcrylic
        ? Math.Min(ThemeService.VideoCornerRadius, Math.Floor(VideoFrame.BorderThickness.Left / (1 - Math.Sqrt(0.5))))
        : ThemeService.VideoCornerRadius;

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
        // Do not put it above the others with Canvas.SetZIndex. The picture then flashes the first time, and the cards do not touch anyway.
        if (FindPlaylistStack(button) is Grid enteredStack)
            MotionHelper.OpenPlaylistStack(enteredStack, true);
        if (button.Tag is HomeShelfRenderer.HomeCardVisual visual)
            MotionHelper.SlideHoverCaption(visual.TitleOverlay, visual.FadeOverlay, true);
    }
    private void OnCardPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button) return;
        MotionHelper.HoverLift(button, false);
        if (FindPlaylistStack(button) is Grid exitedStack)
            MotionHelper.OpenPlaylistStack(exitedStack, false);
        if (button.Tag is HomeShelfRenderer.HomeCardVisual visual)
            MotionHelper.SlideHoverCaption(visual.TitleOverlay, visual.FadeOverlay, false);
    }

    private void StartWaveMotion()
    {
        positionTimer.Tick += OnPositionTick;
        motionTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, settingsService.Settings.Animation.FrameMs));
        motionTimer.Tick += OnMotionTick;
        ProgressWaveCanvas.SizeChanged += OnWaveCanvasSizeChanged;
        VolumeWaveCanvas.SizeChanged += OnWaveCanvasSizeChanged;
    }

    private async void OnPositionTick(object? sender, object e) => await TickPositionAsync();

    private void OnMotionTick(object? sender, object e) => TickMotion();

    private void OnWaveCanvasSizeChanged(object sender, SizeChangedEventArgs e) => DrawWaveBars();

    // The waves move only while someone can see them and there is something to show.
    private bool IsMotionNeeded()
    {
        if (taskbarPlayer.IsShown && playbackClock.IsRunning) return true;
        return AppWindow.IsVisible
            && AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized }
            && (playbackClock.IsRunning || updatePercent is not null || SettingsOverlay.Visibility == Visibility.Visible);
    }

    private void UpdateMotion()
    {
        if (!IsMotionNeeded()) motionTimer.Stop();
        else if (!motionTimer.IsEnabled) motionTimer.Start();
    }

    private void TickMotion()
    {
        UpdateMotion();
        var animation = settingsService.Settings.Animation;
        var elapsedSeconds = motionTimer.Interval.TotalSeconds;
        // In the settings the waves always move, so a new speed can be seen without a song.
        if (playbackClock.IsRunning || updatePercent is not null || SettingsOverlay.Visibility == Visibility.Visible) waveBarRenderer.Move(elapsedSeconds);
        settingsWavePhase += animation.SettingsWaveSpeed * elapsedSeconds;
        if (!playerBarController.IsSeeking) SetSlider(ProgressSlider, playbackClock.Fraction);
        DrawWaveBars();
    }

    private void DrawWaveBars()
    {
        waveBarRenderer.Draw(ProgressWaveCanvas, ProgressWaveTrack, ProgressWaveFill, ProgressHandle, ProgressSlider.Value);
        waveBarRenderer.Draw(VolumeWaveCanvas, VolumeWaveTrack, VolumeWaveFill, VolumeHandle, VolumeSlider.Value);
        taskbarPlayer.DrawVolume(waveBarRenderer, VolumeSlider.Value);
        DrawUpdateWave();
        if (SettingsOverlay.Visibility != Visibility.Visible) return;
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

    private void OnCardOpenChanged()
    {
        UpdateVideoCornerOverlay(ContentHost.XamlRoot?.RasterizationScale ?? 1.0);
        RedrawWaitingSongList();
    }

    private void UpdateVideoCornerOverlay(double scale)
    {
        // The overlay is a window of its own, so the droplet cannot cut it. The rounded video stands in for it meanwhile.
        // It would also lie on top of an open menu. The border below the video looks the same.
        if (CardFlyout.IsAnyOpen || !isPlayerVideoShown || isSwappingPlayerVideo || isFadingInPlayerVideo || isPlayerRevealAnimating || !ShouldShowWebViewSurface() || VideoFrame.Visibility != Visibility.Visible)
        {
            videoCornerOverlay.Hide();
            return;
        }
        try
        {
            var hwnd = WindowInterop.GetHwnd(this);
            var root = Content as UIElement ?? ContentHost;
            var point = VideoFrame.TransformToVisual(root).TransformPoint(new Point(0, 0));
            // Paints the corners outside the round video. With acrylic there is no color that matches the blur.
            var fill = ThemeService.IsAcrylic ? Microsoft.UI.Colors.Transparent : ThemeService.GetColor("LeafBackgroundBrush");
            var border = ThemeService.GetColor("LeafAccentBrush");
            videoCornerOverlay.Show(
                hwnd,
                (int)Math.Round(point.X * scale),
                (int)Math.Round(point.Y * scale),
                (int)Math.Round(VideoFrame.ActualWidth * scale),
                (int)Math.Round(VideoFrame.ActualHeight * scale),
                (int)Math.Round(VideoCornerRadius() * scale),
                (int)Math.Round(VideoFrame.BorderThickness.Left * scale),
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
        UpdateMotion();
        if (!args.DidPositionChange && !args.DidSizeChange) return;
        if (ShouldShowWebViewSurface())
        {
            SyncVideoSurfaceLayout();
            videoCornerOverlay.Raise();
        }
    }

    private void AttachRailMotion()
    {
        foreach (var button in new[] { HomeRailButton, ExploreRailButton, LibraryRailButton, AccountRailButton, SettingsRailButton, ChangeChannelRailButton, LogOutRailButton, UpdateButton, PlayerPreviewButton })
            MotionHelper.LiftOnHover(button, railCleanup);
    }

    private async Task OnMediaPlayPause()
    {
        if (songToResume is not null)
        {
            await ResumeSongAsync(songToResume);
            return;
        }
        if (playerService is not null) await playerService.PlayPauseAsync();
        if (lastNowPlaying is null) return;
        lastNowPlaying.IsPaused = !lastNowPlaying.IsPaused;
        lastDiscordPresenceKey = "";
        await UpdateDiscordPresenceIfChangedAsync(lastNowPlaying);
    }

    private async Task OnMediaNext()
    {
        if (await PlayNextTrackAsync()) return;
        if (playerService is not null) await playerService.NextAsync();
    }

    private async Task OnMediaPrevious()
    {
        if (playbackClock.PositionSeconds > settingsService.Settings.Playback.PreviousRestartSeconds)
        {
            playbackClock.MoveTo(0);
            ShowPosition();
            DrawWaveBars();
            if (songToResume is not null) songToResume.PositionSeconds = 0;
            if (playerService is not null) await playerService.SeekToSecondsAsync(0);
            return;
        }
        if (await PlayAdjacentNativeAsync(-1)) return;
        if (playerService is not null) await playerService.PreviousAsync();
    }

    private static string DefaultCoverPath => Path.Combine(AppContext.BaseDirectory, "Assets", "default_cover.jpg");

    private void ApplyDefaultPlayerArt()
    {
        miniCoverController.ApplyDefault(PlayerArtFront, PlayerArtBack, DefaultCoverPath);
        playerCoverController.ApplyDefault(PlayerPageArtFront, PlayerPageArtBack, DefaultCoverPath);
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
