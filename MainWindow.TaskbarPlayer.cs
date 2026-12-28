using Microsoft.UI.Xaml;

namespace leaftube;

public sealed partial class MainWindow
{
    private readonly TaskbarPlayerPlugin taskbarPlayer;

    private void ShowTaskbarPlayer(NowPlaying nowPlaying) =>
        taskbarPlayer.ShowSong(PlayerTitle.Text, PlayerChannel.Text, ResolveNowPlayingThumbnail(nowPlaying), PlayPauseIcon.Icon, MuteIcon.Icon);

    private TaskbarPlayerWindow CreateTaskbarPlayerWindow()
    {
        var player = new TaskbarPlayerWindow(DefaultCoverPath);
        player.ShownChanged += OnTaskbarPlayerShownChanged;
        player.OpenRequested += ShowFromTray;
        player.PreviousRequested += OnTaskbarPreviousRequested;
        player.PlayPauseRequested += OnTaskbarPlayPauseRequested;
        player.NextRequested += OnTaskbarNextRequested;
        player.MuteRequested += OnTaskbarMuteRequested;
        player.VolumeRequested += OnTaskbarVolumeRequested;
        player.Closed += OnTaskbarPlayerClosed;
        return player;
    }

    private void OnTaskbarPlayerClosed(object sender, WindowEventArgs args)
    {
        if (sender is not TaskbarPlayerWindow player) return;
        player.ShownChanged -= OnTaskbarPlayerShownChanged;
        player.OpenRequested -= ShowFromTray;
        player.PreviousRequested -= OnTaskbarPreviousRequested;
        player.PlayPauseRequested -= OnTaskbarPlayPauseRequested;
        player.NextRequested -= OnTaskbarNextRequested;
        player.MuteRequested -= OnTaskbarMuteRequested;
        player.VolumeRequested -= OnTaskbarVolumeRequested;
        player.Closed -= OnTaskbarPlayerClosed;
    }

    private void OnTaskbarPlayerShownChanged()
    {
        UpdateMotion();
        DrawWaveBars();
    }

    private void OnTaskbarPreviousRequested() => _ = OnMediaPrevious();
    private void OnTaskbarPlayPauseRequested() => _ = OnMediaPlayPause();
    private void OnTaskbarNextRequested() => _ = OnMediaNext();
    private void OnTaskbarMuteRequested() => _ = ToggleMuteAsync();
    private void OnTaskbarVolumeRequested(double level, bool isFinished) => _ = SetVolumeFromTaskbarAsync(level, isFinished);

    private async Task SetVolumeFromTaskbarAsync(double level, bool isFinished)
    {
        SetSlider(VolumeSlider, level);
        SetSlider(SettingsVolumeSlider, level);
        DrawWaveBars();
        if (isFinished)
        {
            settingsService.Settings.YoutubeMusic.VolumeLevel = level;
            settingsService.Save();
        }
        if (playerService is not null) await playerService.SetVolumeAsync(level);
    }
}
