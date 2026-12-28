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
        pollTimer.Tick += async (_, _) => await TryFinishAsync();
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var core = await App.WebViewSession.PrepareAsync(LoginWebView, environment, enableContextMenus: true);
        LoginWebView.DefaultBackgroundColor = ThemeService.GetColor("LeafBackgroundBrush");
        core.NavigationStarting += (_, args) =>
        {
            if (!YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
            {
                args.Cancel = true;
                // YouTube is done but went to its own home page.
                if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) && uri.Host == "www.youtube.com" && uri.AbsolutePath == "/")
                    core.Navigate("https://music.youtube.com/");
            }
            else
                AddressText.Text = args.Uri;
        };
        core.SourceChanged += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(core.Source))
                AddressText.Text = core.Source;
        };
        core.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            if (!string.IsNullOrWhiteSpace(args.Uri) && YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
                core.Navigate(args.Uri);
        };
        core.NavigationCompleted += async (_, _) =>
        {
            await ApplyLoginBackgroundAsync();
            await TryFinishAsync();
        };
        core.Navigate(startUrl);
        pollTimer.Start();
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
        var session = await AccountSession.ReadAsync(LoginWebView);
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
