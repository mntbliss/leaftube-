using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Velopack;

namespace leaftube;

internal static class Program
{
    private const string InstanceKey = "leaftube";

    [STAThread]
    private static void Main(string[] arguments)
    {
        // Must be first: the installer starts the app with its own arguments. The app installs updates itself, below,
        // because doing it here would close a leaftube that is already playing.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var firstInstance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!firstInstance.IsCurrent)
        {
            ShowFirstInstance(firstInstance);
            return;
        }
        if (UpdateService.TryInstallDownloaded(arguments)) return;

        firstInstance.Activated += OnOpenedAgain;
        Application.Start(StartApp);
        firstInstance.Activated -= OnOpenedAgain;
    }

    private static void StartApp(ApplicationInitializationCallbackParams parameters)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
        _ = new App();
    }

    private static void OnOpenedAgain(object? sender, AppActivationArguments activation) => App.OnOpenedAgain(activation);

    private static void ShowFirstInstance(AppInstance firstInstance)
    {
        // Windows lets only the program the user just opened bring a window to the front, so pass that on.
        AllowSetForegroundWindow(firstInstance.ProcessId);
        var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
        Task.Run(RedirectAsync).Wait();

        Task RedirectAsync() => firstInstance.RedirectActivationToAsync(activation).AsTask();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
