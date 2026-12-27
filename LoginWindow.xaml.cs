using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using leaftube.Helpers;

namespace leaftube;

public sealed partial class LoginWindow : Window
{
    private readonly CoreWebView2Environment environment;
    private readonly bool isDarkTheme;
    private readonly DispatcherTimer pollTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool finished;

    public event EventHandler<bool>? LoginClosed;

    public LoginWindow(CoreWebView2Environment environment, bool isDarkTheme)
    {
        this.environment = environment;
        this.isDarkTheme = isDarkTheme;
        InitializeComponent();
        Title = "account";
        ThemeHelper.ApplyElementTheme(RootGrid, isDarkTheme);
        ThemeHelper.ApplyLeafIcons(RootGrid);
        FontHelper.Apply(RootGrid, App.SettingsService.Settings.Window.FontFamily);
        WindowChromeHelper.ApplyBorderlessRounded(this, TitleBarHost);
        var appWindow = WindowInterop.GetAppWindow(this);
        appWindow.Resize(new Windows.Graphics.SizeInt32(980, 740));
        AddressText.Text = "https://accounts.google.com/";
        Closed += OnClosed;
        pollTimer.Tick += async (_, _) => await TryFinishAsync();
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var core = await App.WebViewSession.PrepareAsync(LoginWebView, environment, enableContextMenus: true);
        LoginWebView.DefaultBackgroundColor = isDarkTheme
            ? Windows.UI.Color.FromArgb(255, 42, 51, 40)
            : Windows.UI.Color.FromArgb(255, 183, 194, 168);
        core.NavigationStarting += (_, args) =>
        {
            if (!YoutubeUrlHelper.IsAllowedSessionUrl(args.Uri, true))
                args.Cancel = true;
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
        core.Navigate("https://accounts.google.com/ServiceLogin?ltmpl=music&service=youtube&passive=true&continue=https%3A%2F%2Fmusic.youtube.com%2F");
        pollTimer.Start();
    }

    private async Task ApplyLoginBackgroundAsync()
    {
        var color = isDarkTheme ? "#2A3328" : "#B7C2A8";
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
        var url = LoginWebView.CoreWebView2.Source ?? "";
        if (!YoutubeUrlHelper.IsYoutubeMusicUrl(url)) return;
        try
        {
            var raw = await LoginWebView.ExecuteScriptAsync("""
                (() => {
                  const selectors = [
                    'ytmusic-settings-button img',
                    'ytmusic-nav-bar img',
                    '#avatar-btn img',
                    'button[aria-label*="Account" i] img'
                  ];
                  for (const selector of selectors) {
                    const image = document.querySelector(selector);
                    const src = image && (image.currentSrc || image.src || '');
                    if (src && !src.startsWith('data:')) return src;
                  }
                  const avatar = window.ytcfg && window.ytcfg.data_ && (window.ytcfg.data_.ACCOUNT_PHOTO || window.ytcfg.data_.USER_AVATAR || window.ytcfg.data_.LOGGED_IN_USER_AVATAR);
                  return typeof avatar === 'string' ? avatar : '';
                })()
                """);
            if (string.IsNullOrWhiteSpace(raw) || raw is "null" or "\"\"") return;
            Finish(true);
        }
        catch
        {
        }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) => Finish(false);

    private void OnMinimizeClicked(object sender, RoutedEventArgs e)
    {
        if (WindowInterop.GetAppWindow(this).Presenter is OverlappedPresenter presenter)
            presenter.Minimize();
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e) => Finish(false);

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
            LoginClosed?.Invoke(this, false);
        }
    }

    private void Finish(bool loggedIn)
    {
        if (finished) return;
        finished = true;
        pollTimer.Stop();
        LoginClosed?.Invoke(this, loggedIn);
        Close();
    }
}
