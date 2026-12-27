using leaftube.Models;

namespace leaftube;

public sealed partial class MainWindow
{
    private readonly TaskbarPlayerPlugin taskbarPlayer;

    private void ShowTaskbarPlayer(NowPlaying nowPlaying) =>
        taskbarPlayer.ShowSong(PlayerTitle.Text, PlayerChannel.Text, ResolveNowPlayingThumbnail(nowPlaying), PlayPauseIcon.Icon, MuteIcon.Icon);

    private TaskbarPlayerWindow CreateTaskbarPlayerWindow()
    {
        var player = new TaskbarPlayerWindow(DefaultCoverPath);
        player.ShownChanged += () =>
        {
            UpdateMotion();
            DrawWaveBars();
        };
        player.OpenRequested += ShowFromTray;
        player.PreviousRequested += () => _ = OnMediaPrevious();
        player.PlayPauseRequested += () => _ = OnMediaPlayPause();
        player.NextRequested += () => _ = OnMediaNext();
        player.MuteRequested += () => _ = ToggleMuteAsync();
        player.VolumeRequested += (level, isFinished) => _ = SetVolumeFromTaskbarAsync(level, isFinished);
        return player;
    }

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
