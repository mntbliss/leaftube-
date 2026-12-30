using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// One song of the queue on the player page. It stays as long as its song is in the queue.
internal sealed class QueueCube
{
    private readonly EventCleanup cleanup = new();
    private string? artUrl;

    public QueueCube(CatalogTrack track, Func<string, Brush> getBrush, RoutedEventHandler clicked)
    {
        VideoId = YoutubeUrlHelper.ReadVideoId(track.Href);
        Button = HomeShelfRenderer.CreateQueueCube(track, getBrush, clicked, cleanup);
        LoadArt(track);
    }

    public string VideoId { get; }
    public Button Button { get; }
    public Task ArtLoaded { get; private set; } = Task.CompletedTask;

    // The same song can come with another playlist, title or picture.
    public void Change(CatalogTrack track)
    {
        var isRenamed = Button.Tag is CatalogTrack old && old.Title != track.Title;
        Button.Tag = track;
        if (isRenamed) HomeShelfRenderer.RenameQueueCube(Button, track.Title);
        LoadArt(track);
    }

    public void Close() => cleanup.Run();

    private void LoadArt(CatalogTrack track)
    {
        var url = ImageFallbackHelper.LowResUrl(track.ThumbnailUrl, track.Href);
        if (url == artUrl || Button.Content is not Border frame) return;
        artUrl = url;
        ArtLoaded = HomeShelfRenderer.LoadArtIntoBorderAsync(frame, track.ThumbnailUrl, track.Href);
    }
}
