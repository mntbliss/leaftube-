namespace leaftube.UI.Services;

internal sealed class PlayerBarUiService
{
    private readonly YoutubePlayerService player;

    public PlayerBarUiService(YoutubePlayerService player)
    {
        this.player = player;
    }

    public Task PlayPauseAsync() => player.PlayPauseAsync();
    public Task SetVolumeAsync(double volume) => player.SetVolumeAsync(volume);
    public Task SetMutedAsync(bool muted) => player.SetMutedAsync(muted);
}
