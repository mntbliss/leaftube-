using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using leaftube.Services;
using WinRT.Interop;

namespace leaftube;

public partial class App : Application
{
    public static MainWindow? MainWindowInstance { get; private set; }
    public static SettingsService SettingsService { get; } = new();
    public static WebViewSessionService WebViewSession { get; } = new(SettingsService);
    public static bool IsQuitting { get; set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, args) =>
        {
            try
            {
                var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube");
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "error.log"), DateTime.UtcNow.ToString("o") + " " + args.Exception + Environment.NewLine);
            }
            catch
            {
            }
            args.Handled = true;
        };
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

        foreach (var argument in commandLineArgs)
        {
            if (argument.StartsWith("leaf://", StringComparison.OrdinalIgnoreCase))
                return argument.Trim('"');
        }
        return null;
    }
}
