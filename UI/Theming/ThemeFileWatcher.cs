using Microsoft.UI.Dispatching;

namespace leaftube.UI.Theming;

// Tells when the file of the active theme is saved, so its colors can be seen while editing.
internal sealed class ThemeFileWatcher : IDisposable
{
    // Editors write a file in several steps. This waits until they are done.
    private const int SaveDelayMs = 250;

    private readonly DispatcherQueue queue;
    private readonly DispatcherQueueTimer delay;
    private readonly Action onSaved;
    private FileSystemWatcher? watcher;
    private string watchedPath = "";

    public ThemeFileWatcher(DispatcherQueue dispatcherQueue, Action onSaved)
    {
        queue = dispatcherQueue;
        this.onSaved = onSaved;
        delay = queue.CreateTimer();
        delay.Interval = TimeSpan.FromMilliseconds(SaveDelayMs);
        delay.IsRepeating = false;
        delay.Tick += OnDelayTick;
    }

    private void OnDelayTick(DispatcherQueueTimer sender, object e)
    {
        if (!File.Exists(watchedPath)) return;
        if (CanRead(watchedPath)) onSaved();
        else delay.Start();
    }

    public void Watch(string cssPath)
    {
        if (ThemeCatalog.IsSame(watchedPath, cssPath)) return;
        StopWatching();
        watchedPath = cssPath;
        delay.Stop();
        if (!File.Exists(cssPath)) return;

        watcher = new FileSystemWatcher(Path.GetDirectoryName(cssPath)!, Path.GetFileName(cssPath));
        watcher.Changed += OnFileEvent;
        watcher.Created += OnFileEvent;
        watcher.Renamed += OnFileEvent;
        watcher.EnableRaisingEvents = true;
    }

    public void Dispose()
    {
        delay.Stop();
        delay.Tick -= OnDelayTick;
        StopWatching();
    }

    private void StopWatching()
    {
        if (watcher is null) return;
        watcher.Changed -= OnFileEvent;
        watcher.Created -= OnFileEvent;
        watcher.Renamed -= OnFileEvent;
        watcher.Dispose();
        watcher = null;
    }

    private static bool CanRead(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => queue.TryEnqueue(delay.Start);
}
