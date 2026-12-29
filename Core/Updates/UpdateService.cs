using Velopack;
using Velopack.Sources;

namespace leaftube.Core.Updates;

// Updates the installed app from GitHub Releases. Does nothing when the app is started from a build folder.
internal sealed class UpdateService
{
    private const string RepositoryUrl = "https://github.com/mntbliss/leaftube-";

    // Added when the app restarts after an update, so an update that fails is not tried again and again.
    private const string AfterUpdateArgument = "--after-update";

    private readonly UpdateManager manager = CreateManager();
    private VelopackAsset? downloaded;

    // The version that is open now, like "2.0.3". A build folder has no installed version, only the one of the project file.
    public string CurrentVersion => manager.CurrentVersion?.ToString() ?? typeof(UpdateService).Assembly.GetName().Version?.ToString(3) ?? "";

    // Installs an update that an earlier run downloaded. When this returns true the app must close, and it opens again by itself.
    public static bool TryInstallDownloaded(string[] arguments)
    {
        if (arguments.Contains(AfterUpdateArgument)) return false;
        try
        {
            var manager = CreateManager();
            if (!manager.IsInstalled || manager.UpdatePendingRestart is not { } update) return false;
            InstallAfterExit(manager, update, arguments);
            return true;
        }
        catch (Exception exception)
        {
            ErrorLog.Write("update install", exception);
            return false;
        }
    }

    // Returns the new version when it is downloaded and ready, or null when there is none.
    // Reports from 0 to 100 on another thread, and nothing when there is no new version.
    public async Task<string?> DownloadLatestAsync(Action<int> reportPercent)
    {
        try
        {
            if (!manager.IsInstalled) return null;
            var update = await manager.CheckForUpdatesAsync();
            if (update is null) return null;
            await manager.DownloadUpdatesAsync(update, reportPercent);
            downloaded = update.TargetFullRelease;
            return downloaded.Version.ToString();
        }
        catch (Exception exception)
        {
            // No internet, for example. The next launch tries again.
            ErrorLog.Write("update check", exception);
            return null;
        }
    }

    public void InstallAfterExit()
    {
        if (downloaded is not null) InstallAfterExit(manager, downloaded, []);
    }

    private static void InstallAfterExit(UpdateManager manager, VelopackAsset update, string[] arguments) =>
        manager.WaitExitThenApplyUpdates(update, silent: true, restart: true, [.. arguments, AfterUpdateArgument]);

    private static UpdateManager CreateManager() => new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
}
