using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube;

// Whether songs are liked and saved to the library, and the lists that show them.
public sealed partial class MainWindow
{
    // YouTube can answer with the old state and the old lists for some seconds after a change.
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(20);

    private readonly Dictionary<string, bool> songLikes = [];
    private readonly Dictionary<string, bool> savedSongs = [];
    // When a song was liked or saved here the last time.
    private readonly Dictionary<string, DateTime> songChanges = [];
    private readonly AccountSwitches accountSwitches = new();
    private string shownSongVideoId = "";
    private (string VideoId, Task Load) songStateLoad = ("", Task.CompletedTask);
    private bool isListRedrawWaiting;

    private async void OnLikeClicked(object sender, RoutedEventArgs e)
    {
        if (!IsLoggedIn && !await EnsureLoggedInAsync()) return;
        if (lastNowPlaying is not { VideoId.Length: > 0 } song) return;
        await SetSongLikedAsync(LikeButton, song.VideoId, !IsSongLiked(song), TrackOf(song));
    }

    private async void OnSaveSongClicked(object sender, RoutedEventArgs e)
    {
        if (!IsLoggedIn && !await EnsureLoggedInAsync()) return;
        if (lastNowPlaying is not { VideoId.Length: > 0 } song) return;
        await SetSongSavedAsync(SaveSongButton, song.VideoId, !savedSongs.GetValueOrDefault(song.VideoId), TrackOf(song));
    }

    private static CatalogTrack TrackOf(NowPlaying song) => new()
    {
        Title = song.Title,
        Subtitle = song.Channel,
        ThumbnailUrl = song.ThumbnailUrl,
        Href = MusicUrl.Watch + song.VideoId,
        Duration = FormatTime(song.DurationSeconds),
    };

    private async Task SetSongLikedAsync(Button button, string videoId, bool isLiked, CatalogTrack song)
    {
        await SwitchAsync(button, "like " + videoId, isLiked, Show, LikeAsync);

        void Show(bool isOn)
        {
            songLikes[videoId] = isOn;
            songChanges[videoId] = DateTime.UtcNow;
            ShowSongLiked();
        }

        async Task<string?> LikeAsync(bool isOn)
        {
            await accountActions.SetSongLikedAsync(videoId, isOn);
            ChangeLikedMusic(videoId, isOn, song);
            // A liked song is also in the library's songs. It stays there when it is not liked anymore.
            if (isOn) ChangeLibrarySongs(videoId, isOn, song);
            await RedrawSongListAsync();
            _ = CheckSongLaterAsync(videoId);
            return null;
        }
    }

    private async Task SetSongSavedAsync(Button button, string videoId, bool isSaved, CatalogTrack song)
    {
        await SwitchAsync(button, "save " + videoId, isSaved, Show, SaveAsync);

        void Show(bool isOn)
        {
            savedSongs[videoId] = isOn;
            songChanges[videoId] = DateTime.UtcNow;
            ShowSongSaved();
        }

        async Task<string?> SaveAsync(bool isOn)
        {
            // Read again for every click, because the keys do not work forever.
            if ((await innerTubeCatalog.LoadSongStateAsync(videoId)).Saving is not { } saving) return "youtube only saves songs here, not videos";
            // Sent even when it looks done already, because the state in this answer can be an old one.
            await accountActions.SendSongSavingAsync(isOn ? saving.AddToken : saving.RemoveToken);
            ChangeLibrarySongs(videoId, isOn, song);
            await RedrawSongListAsync();
            _ = CheckSongLaterAsync(videoId);
            return null;
        }
    }

    // The saved copies are changed the same way as YouTube changed its lists. Loading them again now could bring the old ones back.
    private void ChangeLibrarySongs(string videoId, bool include, CatalogTrack song)
    {
        pageCacheService.Change(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Songs)), Change);

        void Change(CatalogPage page)
        {
            var isThere = page.Shelves.Exists(shelf => shelf.Cards.Exists(IsSong));
            if (!include) foreach (var shelf in page.Shelves) shelf.Cards.RemoveAll(IsSong);
            else if (!isThere && page.Shelves.Count > 0) SavedLibrary.InsertCard(page.Shelves[0].Cards, new HomeCard
            {
                Title = song.Title,
                Subtitle = song.Subtitle,
                ThumbnailUrl = song.ThumbnailUrl,
                Href = MusicUrl.Watch + videoId,
                ChannelHref = song.ChannelHref,
                VideoId = videoId,
                MediaKind = CardKind.Song,
            });
        }

        bool IsSong(HomeCard card) => YoutubeUrlHelper.ReadVideoId(card.Href) == videoId;
    }

    private void ChangeLikedMusic(string videoId, bool include, CatalogTrack song)
    {
        pageCacheService.ChangePlaylist(PlaylistService.LikedMusicId, Change);

        void Change(CatalogPage page)
        {
            var isThere = page.Tracks.Exists(IsSong);
            if (isThere == include) return;
            page.Subtitle = SongCount.Add(page.Subtitle, include ? 1 : -1);
            if (!include) page.Tracks.RemoveAll(IsSong);
            else page.Tracks.Insert(0, new CatalogTrack
            {
                Title = song.Title,
                Subtitle = song.Subtitle,
                ThumbnailUrl = song.ThumbnailUrl,
                Href = MusicUrl.Watch + videoId + "&list=" + PlaylistService.LikedMusicId,
                ChannelHref = song.ChannelHref,
                Duration = song.Duration,
            });
        }

        bool IsSong(CatalogTrack track) => YoutubeUrlHelper.ReadVideoId(track.Href) == videoId;
    }

    // An open menu belongs to a card of the page, so the page waits until it is closed.
    private async Task RedrawSongListAsync()
    {
        isListRedrawWaiting = CardFlyout.IsAnyOpen;
        if (isListRedrawWaiting) return;
        var isOpen = currentSection == PageKind.Library && libraryTab == PageTab.Songs
            || YoutubeUrlHelper.ReadPlaylistId(currentUrl) == PlaylistService.LikedMusicId;
        if (isOpen) await RedrawPageAsync();
    }

    private void RedrawWaitingSongList()
    {
        if (isListRedrawWaiting && !CardFlyout.IsAnyOpen) _ = RedrawSongListAsync();
    }

    // Liking a song can also save it, and only YouTube knows that.
    private async Task CheckSongLaterAsync(string videoId)
    {
        await Task.Delay(SettleTime + TimeSpan.FromSeconds(1));
        if (IsLoggedIn && !IsJustChanged(videoId)) await LoadSongStateAsync(videoId);
    }

    private bool IsJustChanged(string videoId) =>
        songChanges.TryGetValue(videoId, out var changed) && DateTime.UtcNow - changed < SettleTime;

    private void ShowSongLiked()
    {
        if (lastNowPlaying is { } song) LikeIcon.BrushKey = SwitchBrushKey(IsSongLiked(song));
    }

    private void ShowSongSaved()
    {
        var videoId = lastNowPlaying?.VideoId ?? "";
        if (IsLoggedIn && videoId.Length > 0 && videoId != shownSongVideoId)
        {
            shownSongVideoId = videoId;
            // The queue and most pages came with an answer. It is shown until YouTube is asked, because it can be days old.
            var known = lastQueueTracks.Concat(currentPage?.Tracks ?? []).FirstOrDefault(track => track.IsSavedSong is not null && YoutubeUrlHelper.ReadVideoId(track.Href) == videoId);
            if (known is not null) savedSongs.TryAdd(videoId, known.IsSavedSong == true);
            _ = LoadSongStateAsync(videoId);
        }
        var isSaved = savedSongs.GetValueOrDefault(videoId);
        SaveSongIcon.BrushKey = SwitchBrushKey(isSaved);
        ToolTipService.SetToolTip(SaveSongButton, isSaved ? "remove from library songs" : "save to library songs");
    }

    // The buttons and the artists both need it for a new song. They share one request.
    private Task LoadSongStateAsync(string videoId)
    {
        if (songStateLoad.VideoId != videoId || songStateLoad.Load.IsCompleted) songStateLoad = (videoId, RequestSongStateAsync(videoId));
        return songStateLoad.Load;
    }

    private async Task RequestSongStateAsync(string videoId)
    {
        try
        {
            var state = await innerTubeCatalog.LoadSongStateAsync(videoId);
            songArtists[videoId] = state.Artists;
            ShowArtists();
            // A click knows better than an answer that can still be the old one.
            if (!IsLoggedIn || IsJustChanged(videoId)) return;
            if (state.IsLiked is { } isLiked) songLikes[videoId] = isLiked;
            savedSongs[videoId] = state.Saving?.IsSaved == true;
            ShowSongLiked();
            ShowSongSaved();
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("song state", exception);
        }
    }

    // The YouTube page behind the player does not notice what is changed here, so it only counts until YouTube was asked.
    private bool IsSongLiked(NowPlaying song) => songLikes.TryGetValue(song.VideoId ?? "", out var isLiked) ? isLiked : song.IsLiked;
}
