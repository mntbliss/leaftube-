using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;


namespace leaftube;

public partial class App : Application
{
    public static MainWindow? MainWindowInstance { get; private set; }
    public static SettingsService SettingsService { get; } = new();
    public static WebViewSessionService WebViewSession { get; } = new(SettingsService);
    public static bool IsQuitting { get; set; }

    public App()
    {
        // Before InitializeComponent, because its own handler stops the debugger before the error is written.
        UnhandledException += OnUnhandledException;
        InitializeComponent();
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        ErrorLog.Write($"unhandled {args.Message}", args.Exception);
        args.Handled = true;
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        SettingsService.Load();
        ProtocolRegistration.EnsureLeafProtocol();

        AppActivationArguments? activationArgs = null;
        try { activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs(); } catch { }
        var leafUrl = ProtocolRegistration.ExtractLeafUrl(activationArgs, Environment.GetCommandLineArgs());

        MainWindowInstance = new MainWindow();
        MainWindowInstance.Activate();
        if (!string.IsNullOrWhiteSpace(leafUrl))
            MainWindowInstance.HandleLeafUrl(leafUrl);
        _ = MainWindowInstance.DownloadUpdateAsync();
    }

    // leaftube was opened while it was already running. This comes from another thread.
    public static void OnOpenedAgain(AppActivationArguments activation)
    {
        // Read here, because the other leaftube closes right after this returns.
        var leafUrl = ProtocolRegistration.ExtractLeafUrl(activation, []);
        if (MainWindowInstance is not { } window) return;
        window.DispatcherQueue.TryEnqueue(Show);

        void Show()
        {
            window.ShowFromTray();
            if (leafUrl is not null) window.HandleLeafUrl(leafUrl);
        }
    }
}

internal static class ProtocolRegistration
{
    public static void EnsureLeafProtocol()
    {
        try
        {
            var exePath = Environment.ProcessPath ?? "";
            if (string.IsNullOrWhiteSpace(exePath)) return;
            using var protocolKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\leaf");
            protocolKey?.SetValue("", "URL:leaftube Protocol");
            protocolKey?.SetValue("URL Protocol", "");
            using var commandKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\leaf\shell\open\command");
            commandKey?.SetValue("", $"\"{exePath}\" \"%1\"");
        }
        catch
        {
            // protocol registration is best-effort for unpackaged runs
        }
    }

    public static string? ExtractLeafUrl(AppActivationArguments? activationArgs, string[] commandLineArgs)
    {
        if (activationArgs?.Kind == ExtendedActivationKind.Protocol && activationArgs.Data is Windows.ApplicationModel.Activation.IProtocolActivatedEventArgs protocolArgs)
            return protocolArgs.Uri?.ToString();

        if (activationArgs?.Kind == ExtendedActivationKind.Launch && activationArgs.Data is Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs launchArgs)
            commandLineArgs = [.. commandLineArgs, .. launchArgs.Arguments.Split([' ', '"'], StringSplitOptions.RemoveEmptyEntries)];

        foreach (var argument in commandLineArgs)
        {
            if (argument.StartsWith("leaf://", StringComparison.OrdinalIgnoreCase))
                return argument.Trim('"');
        }
        return null;
    }
}
