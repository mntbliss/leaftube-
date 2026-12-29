using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace leaftube;

// The artists of the playing song, as circles below its name on the player page. A song can have many.
public sealed partial class MainWindow
{
    private const double ArtistCircleSize = 34;

    private readonly Dictionary<string, List<ArtistLink>> songArtists = [];
    // By channel id. Each one is asked once per start.
    private readonly Dictionary<string, string> artistPictures = [];
    private readonly EventCleanup artistCleanup = new();
    private SmoothScroll? artistScroll;
    private string artistsVideoId = "";
    private bool areArtistsShown;

    private void ShowArtists()
    {
        if (!isPlayerPageVisible) return;
        var videoId = lastNowPlaying?.VideoId ?? "";
        if (videoId != artistsVideoId)
        {
            artistsVideoId = videoId;
            areArtistsShown = false;
            ClearArtists();
            if (videoId.Length > 0 && !songArtists.ContainsKey(videoId))
            {
                // The queue came with the artists of its songs.
                var known = lastQueueTracks.Find(track => track.Artists.Count > 0 && YoutubeUrlHelper.ReadVideoId(track.Href) == videoId);
                if (known is not null) songArtists[videoId] = known.Artists;
                else _ = LoadSongStateAsync(videoId);
            }
        }
        if (areArtistsShown || !songArtists.TryGetValue(videoId, out var artists)) return;
        areArtistsShown = true;
        if (artists.Count == 0) return;

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var artist in artists) row.Children.Add(CreateArtist(artist));
        artistScroll = HomeShelfRenderer.CreateSidewaysScroller(row, OnArtistsWheel, CanScrollArtists, artistCleanup);
        ArtistHost.Children.Add(artistScroll.Scroller);
        FontHelper.Apply(row, settingsService.Settings.Window.FontFamily);
        PlayerPageChannel.Visibility = Visibility.Collapsed;
    }

    // Until the artists are known, only the name of the channel is there.
    private void ClearArtists()
    {
        artistCleanup.Run();
        artistScroll = null;
        ArtistHost.Children.Clear();
        PlayerPageChannel.Visibility = Visibility.Visible;
    }

    private Button CreateArtist(ArtistLink artist)
    {
        var circle = new Border
        {
            Width = ArtistCircleSize,
            Height = ArtistCircleSize,
            CornerRadius = new CornerRadius(ArtistCircleSize / 2),
            BorderBrush = GetThemeBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(2),
            Background = GetThemeBrush("LeafSurfaceBrush"),
            // Stays when there is no picture.
            Child = new TextBlock
            {
                Text = artist.Name[..1].ToLowerInvariant(),
                Foreground = GetThemeBrush("LeafTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = double.NaN,
            Height = ArtistCircleSize + 8,
            Tag = artist,
            // Some names have no channel behind them.
            IsHitTestVisible = artist.ChannelId.Length > 0,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(4, 0, 10, 0),
                Children =
                {
                    circle,
                    new TextBlock { Text = artist.Name, MaxWidth = 190, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = GetThemeBrush("LeafTextBrush"), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        if (artist.ChannelId.Length == 0) return button;
        ToolTipService.SetToolTip(button, "open " + artist.Name);
        artistCleanup.Click(button, OnArtistClicked);
        _ = LoadArtistPictureAsync(circle, artist.ChannelId);
        return button;
    }

    private async Task LoadArtistPictureAsync(Border circle, string channelId)
    {
        if (!artistPictures.TryGetValue(channelId, out var pictureUrl))
        {
            try
            {
                pictureUrl = pageCacheService.TryGet(CacheKeyFor(PageKind.Profile, ChannelUrl(channelId)), out var saved, out _) && saved.AvatarUrl.Length > 0
                    ? saved.AvatarUrl
                    : await innerTubeCatalog.LoadChannelPictureAsync(channelId);
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("artist picture", exception);
                return;
            }
            artistPictures[channelId] = pictureUrl;
        }
        if (pictureUrl.Length > 0 && await HomeShelfRenderer.LoadArtIntoBorderAsync(circle, pictureUrl)) circle.Child = null;
    }

    private static string ChannelUrl(string channelId) => MusicUrl.Browse + channelId;

    private bool CanScrollArtists() => artistScroll is { End: > 0 };

    private void OnArtistsWheel(object sender, PointerRoutedEventArgs e) => artistScroll?.ScrollByWheel(e);

    private async void OnArtistClicked(object sender, RoutedEventArgs e)
    {
        if (RowDrag.IsDragging || sender is not Button { Tag: ArtistLink artist }) return;
        await OpenNativePageAsync(PageKind.Profile, ChannelUrl(artist.ChannelId), pushHistory: true);
    }
}
