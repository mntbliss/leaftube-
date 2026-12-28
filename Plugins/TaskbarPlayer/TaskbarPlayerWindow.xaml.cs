using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace leaftube.Plugins;

// The small round player that sits in the Windows taskbar.
public sealed partial class TaskbarPlayerWindow : Window
{
    private const double PlayerWidth = 158;
    private const double PlayerHeight = 42;

    private readonly CoverArtController coverController = new();
    private readonly TransparentBackdrop backdrop = new();
    private readonly TaskbarDock dock;
    private readonly DispatcherTimer closeVolumeTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private WaveBarRenderer? waveRenderer;
    private bool isOverVolume;
    private double volume;

    public TaskbarPlayerWindow(string defaultCoverPath)
    {
        InitializeComponent();
        var hwnd = WindowInterop.GetHwnd(this);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }
        backdrop.Attach(hwnd);
        SystemBackdrop = backdrop;
        dock = new TaskbarDock(hwnd, PlayerWidth, PlayerHeight);
        dock.ShownChanged += OnDockShownChanged;
        closeVolumeTimer.Tick += OnCloseVolumeTick;
        coverController.ApplyDefault(CoverFront, CoverBack, defaultCoverPath);
        Pill.SizeChanged += OnPillSizeChanged;
        Closed += OnClosed;
        ApplyTheme();
    }

    private void OnDockShownChanged()
    {
        if (!dock.IsShown) CloseVolume();
        ShownChanged?.Invoke();
    }

    private void OnCloseVolumeTick(object? sender, object e)
    {
        if (!isOverVolume && !IsVolumeDragging) CloseVolume();
    }

    private void OnPillSizeChanged(object sender, SizeChangedEventArgs e) => Pill.CornerRadius = new CornerRadius(e.NewSize.Height / 2);

    private void OnClosed(object sender, WindowEventArgs args)
    {
        CloseVolume();
        dock.Dispose();
        dock.ShownChanged -= OnDockShownChanged;
        closeVolumeTimer.Tick -= OnCloseVolumeTick;
        Pill.SizeChanged -= OnPillSizeChanged;
        Closed -= OnClosed;
    }

    public bool IsShown => dock.IsShown;
    public bool IsVolumeDragging { get; private set; }

    public event Action? ShownChanged;
    public event Action? OpenRequested;
    public event Action? PreviousRequested;
    public event Action? PlayPauseRequested;
    public event Action? NextRequested;
    public event Action? MuteRequested;
    // The second value is true when the drag is over and the volume can be saved.
    public event Action<double, bool>? VolumeRequested;

    public void SetEnabled(bool isOn) => dock.SetEnabled(isOn);

    public void ApplyTheme()
    {
        ThemeService.ApplyElementTheme(Pill);
        ThemeService.ApplyElementTheme(VolumePill);
    }

    public void RebuildHandle() => LeafIcon.RebuildHandles(VolumePill);

    public void ShowSong(string title, string channel, string? thumbnailUrl)
    {
        ToolTipService.SetToolTip(CoverButton, string.IsNullOrWhiteSpace(channel) ? title : $"{title}\n{channel}");
        if (!string.IsNullOrWhiteSpace(thumbnailUrl))
            _ = coverController.SetAsync(CoverFront, CoverBack, thumbnailUrl, new CoverArtController.DispatcherQueueSafe(DispatcherQueue));
    }

    public void ShowState(string playPauseIcon, string muteIcon)
    {
        PlayPauseIcon.Icon = playPauseIcon;
        MuteIcon.Icon = muteIcon;
    }

    internal void DrawVolume(WaveBarRenderer renderer, double level)
    {
        if (!IsVolumeDragging) volume = level;
        waveRenderer = renderer;
        if (VolumePopup.IsOpen) renderer.Draw(WaveCanvas, WaveTrack, WaveFill, WaveHandle, volume);
    }

    private void OnCoverClicked(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();
    private void OnPreviousClicked(object sender, RoutedEventArgs e) => PreviousRequested?.Invoke();
    private void OnPlayPauseClicked(object sender, RoutedEventArgs e) => PlayPauseRequested?.Invoke();
    private void OnNextClicked(object sender, RoutedEventArgs e) => NextRequested?.Invoke();
    private void OnMuteClicked(object sender, RoutedEventArgs e) => MuteRequested?.Invoke();

    private void OnVolumeEntered(object sender, PointerRoutedEventArgs e)
    {
        isOverVolume = true;
        closeVolumeTimer.Stop();
        if (VolumePopup.IsOpen) return;
        // The popup is above the taskbar. Going there would make a self-hiding taskbar take the player away.
        dock.SetHeld(true);
        VolumePopup.IsOpen = true;
    }

    // Waits a moment, so the mouse can cross the gap between the button and the popup.
    private void OnVolumeExited(object sender, PointerRoutedEventArgs e)
    {
        isOverVolume = false;
        closeVolumeTimer.Start();
    }

    private void CloseVolume()
    {
        closeVolumeTimer.Stop();
        if (!VolumePopup.IsOpen) return;
        VolumePopup.IsOpen = false;
        dock.SetHeld(false);
    }

    private void OnVolumePopupOpened(object? sender, object e) => DrawCurrentVolume();

    private void OnWaveSizeChanged(object sender, SizeChangedEventArgs e) => DrawCurrentVolume();

    private void DrawCurrentVolume()
    {
        if (waveRenderer is not null) DrawVolume(waveRenderer, volume);
    }

    private void OnVolumePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        IsVolumeDragging = VolumeHost.CapturePointer(e.Pointer);
        MoveVolume(e, isFinished: false);
    }

    private void OnVolumePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (IsVolumeDragging) MoveVolume(e, isFinished: false);
    }

    private void OnVolumePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!IsVolumeDragging) return;
        MoveVolume(e, isFinished: true);
        IsVolumeDragging = false;
        VolumeHost.ReleasePointerCapture(e.Pointer);
        closeVolumeTimer.Start();
    }

    private void MoveVolume(PointerRoutedEventArgs e, bool isFinished)
    {
        volume = PointerBarHelper.FractionFromPointer(VolumeHost, e);
        VolumeRequested?.Invoke(volume, isFinished);
    }
}
