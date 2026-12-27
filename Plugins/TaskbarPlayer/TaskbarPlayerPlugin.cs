namespace leaftube.Plugins;

// Shows the small player in the Windows taskbar. Its window is made when the first song plays.
public sealed class TaskbarPlayerPlugin : ILeafPlugin
{
    public const string PluginId = "TaskbarPlayer";

    private readonly Func<TaskbarPlayerWindow> createWindow;
    private TaskbarPlayerWindow? window;
    private (string Title, string Channel, string? ThumbnailUrl)? song;
    private (string PlayPauseIcon, string MuteIcon) state;
    private bool isClosed;

    public TaskbarPlayerPlugin(bool isEnabled, Func<TaskbarPlayerWindow> createWindow)
    {
        IsEnabled = isEnabled;
        this.createWindow = createWindow;
    }

    public string Id => PluginId;
    public string Name => "taskbar player";
    public bool IsEnabled { get; private set; }
    public bool IsShown => window?.IsShown == true;
    public bool IsVolumeDragging => window?.IsVolumeDragging == true;

    public void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
        if (isEnabled) Refresh();
        else window?.SetEnabled(false);
    }

    // Remembers the song, so it is there when the plugin is turned on later.
    public void ShowSong(string title, string channel, string? thumbnailUrl, string playPauseIcon, string muteIcon)
    {
        song = (title, channel, thumbnailUrl);
        state = (playPauseIcon, muteIcon);
        Refresh();
    }

    public void ShowState(string playPauseIcon, string muteIcon)
    {
        state = (playPauseIcon, muteIcon);
        window?.ShowState(playPauseIcon, muteIcon);
    }

    public void ApplyTheme() => window?.ApplyTheme();

    public void RebuildHandle() => window?.RebuildHandle();

    internal void DrawVolume(WaveBarRenderer renderer, double level) => window?.DrawVolume(renderer, level);

    public void Close()
    {
        isClosed = true;
        window?.Close();
        window = null;
    }

    public Task StartAsync() => Task.CompletedTask;

    public Task StopAsync()
    {
        Close();
        return Task.CompletedTask;
    }

    public Task OnNativeEventAsync(string eventName, string payloadJson) => Task.CompletedTask;

    private void Refresh()
    {
        if (!IsEnabled || isClosed || song is not { } current) return;
        window ??= createWindow();
        window.ShowSong(current.Title, current.Channel, current.ThumbnailUrl);
        window.ShowState(state.PlayPauseIcon, state.MuteIcon);
        window.SetEnabled(true);
    }
}
