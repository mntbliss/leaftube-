using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using leaftube.Services;

namespace leaftube.Helpers;

internal sealed class PlayerBarController
{
    public bool IsSeeking { get; private set; }
    public bool IsVolumeDragging { get; private set; }
    public bool IsSyncing { get; set; }
    public double ProgressHoverFraction { get; private set; }

    public void BeginSeek(FrameworkElement host, PointerRoutedEventArgs args, Slider progressSlider, Action redraw)
    {
        IsSeeking = true;
        host.CapturePointer(args.Pointer);
        SetProgressFromPointer(host, args, progressSlider, redraw);
    }

    public void MoveSeek(FrameworkElement host, PointerRoutedEventArgs args, Slider progressSlider, Action redraw, Action<double> updateTooltip)
    {
        ProgressHoverFraction = PointerBarHelper.FractionFromPointer(host, args);
        updateTooltip(IsSeeking ? progressSlider.Value : ProgressHoverFraction);
        if (!IsSeeking || !PointerBarHelper.IsLeftButtonPressed(host, args)) return;
        SetProgressFromPointer(host, args, progressSlider, redraw);
    }

    public async Task FinishSeekAsync(FrameworkElement host, PointerRoutedEventArgs args, Slider progressSlider, YoutubePlayerService? playerService, Action redraw)
    {
        if (!IsSeeking) return;
        IsSeeking = false;
        try { host.ReleasePointerCapture(args.Pointer); } catch { }
        if (playerService is not null) await playerService.SeekToFractionAsync(progressSlider.Value);
        redraw();
    }

    public void BeginVolume(FrameworkElement host, PointerRoutedEventArgs args)
    {
        IsVolumeDragging = true;
        host.CapturePointer(args.Pointer);
    }

    public async Task ApplyVolumeFromPointerAsync(
        FrameworkElement host,
        PointerRoutedEventArgs args,
        Slider volumeSlider,
        Slider settingsVolumeSlider,
        YoutubePlayerService? playerService,
        Action redraw)
    {
        var volumeLevel = PointerBarHelper.FractionFromPointer(host, args);
        IsSyncing = true;
        volumeSlider.Value = volumeLevel;
        settingsVolumeSlider.Value = volumeLevel;
        IsSyncing = false;
        redraw();
        if (playerService is not null) await playerService.SetVolumeAsync(volumeLevel);
    }

    public async Task FinishVolumeAsync(
        FrameworkElement host,
        PointerRoutedEventArgs args,
        Slider volumeSlider,
        Slider settingsVolumeSlider,
        YoutubePlayerService? playerService,
        Action redraw,
        Action<double> saveVolume)
    {
        if (!IsVolumeDragging) return;
        await ApplyVolumeFromPointerAsync(host, args, volumeSlider, settingsVolumeSlider, playerService, redraw);
        IsVolumeDragging = false;
        try { host.ReleasePointerCapture(args.Pointer); } catch { }
        saveVolume(volumeSlider.Value);
    }

    private void SetProgressFromPointer(FrameworkElement host, PointerRoutedEventArgs args, Slider progressSlider, Action redraw)
    {
        progressSlider.Value = PointerBarHelper.FractionFromPointer(host, args);
        redraw();
    }
}
