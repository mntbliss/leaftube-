using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;


namespace leaftube;

public sealed partial class LoginWindow : Window
{
    // The same address as the sign-in button of YouTube Music. It comes back through youtube.com/signin,
    // because without that step only Google is signed in and YouTube is not.
    private const string SignInUrl = "https://accounts.google.com/ServiceLogin?ltmpl=music&service=youtube&uilel=3&passive=true&continue="
        + "https%3A%2F%2Fwww.youtube.com%2Fsignin%3Faction_handle_signin%3Dtrue%26app%3Ddesktop%26next%3Dhttps%253A%252F%252Fmusic.youtube.com%252F";

    // YouTube's own list of the account's channels. Picking one comes back to YouTube Music.
    private const string ChangeChannelUrl = "https://www.youtube.com/channel_switcher?next=https%3A%2F%2Fmusic.youtube.com%2F";

    private readonly CoreWebView2Environment environment;
    private readonly string startUrl;
    private readonly DispatcherTimer pollTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool finished;

    // Has the account when the user signed in, or null when the window was closed before that.
    public event EventHandler<AccountSession?>? LoginClosed;

    public LoginWindow(CoreWebView2Environment environment, bool isChangingChannel)
    {
        this.environment = environment;
        startUrl = isChangingChannel ? ChangeChannelUrl : SignInUrl;
        InitializeComponent();
        Title = "account";
        ThemeService.ApplyElementTheme(RootGrid);
        FontHelper.Apply(RootGrid, App.SettingsService.Settings.Window.FontFamily);
        WindowChromeHelper.ApplyBorderlessRounded(this, TitleBarHost);
        var appWindow = WindowInterop.GetAppWindow(this);
        appWindow.Resize(new Windows.Graphics.SizeInt32(980, 740));
        AddressText.Text = startUrl;
        Closed += OnClosed;
        pollTimer.Tick += OnPollTick;
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var core = await App.WebViewSession.PrepareAsync(LoginWebView, environment, enableContextMenus: true);
        // The window was closed while its browser was starting.
        if (finished) return;
        LoginWebView.DefaultBackgroundColor = ThemeService.GetColor("LeafBackgroundBrush");
        core.NavigationStarting += OnNavigationStarting;
        core.SourceChanged += OnSourceChanged;
        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationCompleted += OnNavigationCompleted;
        core.Navigate(startUrl);
        pollTimer.Start();
    }

    private async void OnPollTick(object? sender, object e) => await TryFinishAsync();

    private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
        {
            AddressText.Text = args.Uri;
            return;
        }
        args.Cancel = true;
        // YouTube is done but went to its own home page.
        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) && uri.Host == "www.youtube.com" && uri.AbsolutePath == "/")
            sender.Navigate("https://music.youtube.com/");
    }

    private void OnSourceChanged(CoreWebView2 sender, CoreWebView2SourceChangedEventArgs args)
    {
        if (!string.IsNullOrWhiteSpace(sender.Source))
            AddressText.Text = sender.Source;
    }

    private void OnNewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (!string.IsNullOrWhiteSpace(args.Uri) && YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
            sender.Navigate(args.Uri);
    }

    private async void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        await ApplyLoginBackgroundAsync();
        await TryFinishAsync();
    }

    private async Task ApplyLoginBackgroundAsync()
    {
        var color = ThemeService.ToCss(ThemeService.GetColor("LeafBackgroundBrush"));
        try
        {
            await LoginWebView.ExecuteScriptAsync($$"""
                (() => {
                  document.documentElement.style.background = '{{color}}';
                  if (document.body) document.body.style.background = '{{color}}';
                })()
                """);
        }
        catch
        {
        }
    }

    private async Task TryFinishAsync()
    {
        if (finished || LoginWebView.CoreWebView2 is null) return;
        AccountSession? session;
        try
        {
            session = await AccountSession.ReadAsync(LoginWebView);
        }
        catch (Exception) when (finished)
        {
            // The window was closed while its page was asked.
            return;
        }
        if (session is { IsLoggedIn: true }) Finish(session);
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) => Finish(null);

    private void OnMinimizeClicked(object sender, RoutedEventArgs e)
    {
        if (WindowInterop.GetAppWindow(this).Presenter is OverlappedPresenter presenter)
            presenter.Minimize();
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e) => Finish(null);

    private void OnAddressClicked(object sender, RoutedEventArgs e)
    {
        var address = AddressText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(address)) return;
        var package = new DataPackage();
        package.SetText(address);
        Clipboard.SetContent(package);
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        pollTimer.Stop();
        if (!finished)
        {
            finished = true;
            LoginClosed?.Invoke(this, null);
        }
        Closed -= OnClosed;
        pollTimer.Tick -= OnPollTick;
        UnsubscribeWebView();
        // Its browser would keep running without this.
        LoginWebView.Close();
    }

    private void UnsubscribeWebView()
    {
        try
        {
            if (LoginWebView.CoreWebView2 is not { } core) return;
            core.NavigationStarting -= OnNavigationStarting;
            core.SourceChanged -= OnSourceChanged;
            core.NewWindowRequested -= OnNewWindowRequested;
            core.NavigationCompleted -= OnNavigationCompleted;
            App.WebViewSession.Release(core);
        }
        catch (Exception exception)
        {
            // Its browser can be gone already.
            ErrorLog.Write("close login", exception);
        }
    }

    private void Finish(AccountSession? session)
    {
        if (finished) return;
        finished = true;
        pollTimer.Stop();
        LoginClosed?.Invoke(this, session);
        Close();
    }
}
