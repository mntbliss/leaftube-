using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace leaftube;

// The menu of a right click on a song, a video, a playlist or an album.
// The pages listen once for all their cards, and a menu is only made when it is opened.
public sealed partial class MainWindow
{
    private const string DeleteQuestionNote = "this can't be undone (´;ω;`)";

    // YouTube only lists the own playlists together with a video. For a playlist it does not matter which one.
    private const string AnyVideoId = "jNQXAC9IVRw";

    private async void OnCardContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (FindCard(e.OriginalSource as DependencyObject) is not { } button) return;
        e.Handled = true;
        // Without a position it was opened with the keyboard.
        Point? position = e.TryGetPosition(button, out var point) ? point : null;
        switch (button.Tag)
        {
            case CatalogTrack track:
                await ShowSongActionsAsync(button, position, track);
                break;
            case HomeShelfRenderer.HomeCardVisual { Card: var card }:
                var kind = HomeShelfRenderer.ResolveMediaKind(card);
                if (kind is "song" or "video") await ShowSongActionsAsync(button, position, TrackFor(card));
                else if (kind is "playlist" or "album") await ShowListActionsAsync(button, position, card, isAlbum: kind == "album");
                break;
        }
    }

    private static Button? FindCard(DependencyObject? node)
    {
        while (node is not null and not Button { Tag: CatalogTrack or HomeShelfRenderer.HomeCardVisual })
            node = VisualTreeHelper.GetParent(node);
        return node as Button;
    }

    private static CatalogTrack TrackFor(HomeCard card) => new()
    {
        Title = card.Title,
        Subtitle = card.Subtitle,
        ThumbnailUrl = card.ThumbnailUrl,
        Href = card.Href,
        IsSavedSong = card.IsSavedSong,
    };

    private async Task ShowSongActionsAsync(Button button, Point? position, CatalogTrack song)
    {
        var videoId = YoutubeUrlHelper.ReadVideoId(song.Href);
        if (videoId.Length == 0) return;
        if (!IsLoggedIn)
        {
            ShowMenu(button, [MenuNote("log in to like and save songs")], position: position);
            return;
        }
        // Only the first time this asks YouTube.
        var options = await TryReadPlaylistOptionsAsync(videoId);
        var cleanup = new EventCleanup();
        var isOpen = true;
        var isLiked = false;
        var isSaved = false;
        var like = new MenuFlyoutItem();
        var save = new MenuFlyoutItem();
        ShowStates();
        like.Click += OnLikeClicked;
        save.Click += OnSaveClicked;
        cleanup.Add(Close);

        var playlists = new MenuFlyoutSubItem { Text = "add to playlist" };
        if (options is null) playlists.Items.Add(MenuNote("could not load your playlists"));
        else if (options.Count == 0) playlists.Items.Add(MenuNote("you have no playlists yet"));
        else
        {
            foreach (var option in options)
            {
                playlists.Items.Add(CreatePlaylistItem(option, videoId, song, button, cleanup));
                _ = FindSongInPlaylistAsync(option, videoId);
            }
        }

        List<MenuFlyoutItemBase> items = [like, save, playlists];
        // Only the songs of the open playlist have a place in it. The ones YouTube suggests below them do not.
        if (currentPage is { IsOwnPlaylist: true } page && song.SetVideoId.Length > 0 && page.Tracks.Contains(song) && !IsInsideQueue(button))
        {
            var playlistId = YoutubeUrlHelper.ReadPlaylistId(page.Href);
            var option = options?.Find(option => option.Id == playlistId) ?? new PlaylistOption(playlistId, page.Title, hasSong: true);
            var remove = CreateDangerItem("remove from this playlist");
            remove.Click += OnRemoveClicked;
            cleanup.Add(StopRemove);
            items.Add(new MenuFlyoutSeparator());
            items.Add(remove);

            async void OnRemoveClicked(object sender, RoutedEventArgs e) => await SetInPlaylistAsync(option, videoId, song, include: false, button);
            void StopRemove() => remove.Click -= OnRemoveClicked;
        }
        ShowMenu(button, items, cleanup, position);
        if (KnownLike(videoId) is null || !savedSongs.ContainsKey(videoId))
        {
            await LoadSongStateAsync(videoId);
            if (isOpen) ShowStates();
        }

        void ShowStates()
        {
            isLiked = KnownLike(videoId) == true;
            isSaved = savedSongs.TryGetValue(videoId, out var isKnownSaved) ? isKnownSaved : song.IsSavedSong == true;
            like.Text = isLiked ? "unlike" : "like";
            save.Text = isSaved ? "remove from library songs" : "save to library songs";
        }

        async void OnLikeClicked(object sender, RoutedEventArgs e) => await SetSongLikedAsync(button, videoId, !isLiked);
        async void OnSaveClicked(object sender, RoutedEventArgs e) => await SetSongSavedAsync(button, videoId, !isSaved);

        void Close()
        {
            isOpen = false;
            like.Click -= OnLikeClicked;
            save.Click -= OnSaveClicked;
        }
    }

    private bool? KnownLike(string videoId)
    {
        if (songLikes.TryGetValue(videoId, out var isLiked)) return isLiked;
        return lastNowPlaying?.VideoId == videoId ? lastNowPlaying.IsLiked : null;
    }

    private async Task ShowListActionsAsync(Button button, Point? position, HomeCard card, bool isAlbum)
    {
        var playlistId = YoutubeUrlHelper.ReadPlaylistId(card.Href);
        if (playlistId == PlaylistService.LikedMusicId) return;
        if (!IsLoggedIn)
        {
            ShowMenu(button, [MenuNote("log in to save playlists")], position: position);
            return;
        }
        var cleanup = new EventCleanup();
        if (isAlbum || IsAlbumId(playlistId))
        {
            ShowAlbumActions(button, position, card, cleanup);
            return;
        }
        if (await TryReadPlaylistOptionsAsync(lastNowPlaying?.VideoId is { Length: > 0 } videoId ? videoId : AnyVideoId) is not { } options)
        {
            ShowMenu(button, [MenuNote("could not load your playlists")], position: position);
            return;
        }
        var isOwn = options.Exists(option => option.Id == playlistId);
        var isSaved = savedLibrary.Playlists.Exists(saved => YoutubeUrlHelper.ReadPlaylistId(saved.Href) == playlistId);
        var item = isOwn ? CreateDangerItem("delete (be careful! (´;ω;`))") : new MenuFlyoutItem { Text = isSaved ? "remove from library" : "save to library" };
        item.Click += OnClicked;
        cleanup.Add(Unsubscribe);
        ShowMenu(button, [item], cleanup, position);

        async void OnClicked(object sender, RoutedEventArgs e)
        {
            if (isOwn) AskToDeletePlaylist(button, playlistId, card.Title);
            else if (await SetListSavedAsync(button, playlistId, card, !isSaved)) await RedrawPlaylistsAsync();
        }

        void Unsubscribe() => item.Click -= OnClicked;
    }

    // Whether an album is saved, and the id that saves it, are only on its page.
    private async void ShowAlbumActions(Button button, Point? position, HomeCard card, EventCleanup cleanup)
    {
        var isOpen = true;
        CatalogPage? page = null;
        var save = new MenuFlyoutItem { Text = "save to library", IsEnabled = false };
        save.Click += OnClicked;
        cleanup.Add(Close);
        ShowMenu(button, [save], cleanup, position);
        page = await LoadListPageAsync(card.Href);
        if (!isOpen) return;
        if (page is null)
        {
            save.Text = "could not load this album";
            return;
        }
        save.Text = page.IsSaved ? "remove from library" : "save to library";
        save.IsEnabled = true;

        async void OnClicked(object sender, RoutedEventArgs e)
        {
            if (page is null) return;
            var isSaved = !page.IsSaved;
            if (!await SetListSavedAsync(button, page.PlaylistId, card, isSaved)) return;
            page.IsSaved = page.IsLiked = isSaved;
            pageCacheService.Set(CacheKeyFor(YoutubeUrlHelper.SectionForUrl(page.RequestedHref), page.RequestedHref), page);
        }

        void Close()
        {
            isOpen = false;
            save.Click -= OnClicked;
        }
    }

    // Kept like any opened page, so opening the album afterwards does not load it again.
    private async Task<CatalogPage?> LoadListPageAsync(string href)
    {
        var url = YoutubeUrlHelper.CanonicalizeHref(href);
        var cacheKey = CacheKeyFor(YoutubeUrlHelper.SectionForUrl(url), url);
        if (pageCacheService.TryGet(cacheKey, out var saved, out var isStale) && !isStale && HasContent(saved)) return saved;
        try
        {
            var page = await innerTubeCatalog.LoadPageAsync(url);
            page.RequestedHref = url;
            if (page.PlaylistId.Length == 0) return null;
            if (HasContent(page)) pageCacheService.Set(cacheKey, page);
            return page;
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("album actions", exception);
            return null;
        }
    }

    private static bool IsAlbumId(string playlistId) => playlistId.StartsWith("OLAK5uy_", StringComparison.Ordinal);

    // For YouTube a saved playlist and a saved album are the same. The app shows them in different tabs of the library.
    private async Task<bool> SetListSavedAsync(Button button, string playlistId, HomeCard card, bool isSaved)
    {
        if (playlistId.Length == 0 || !await TryAccountActionAsync(button, SaveAsync)) return false;
        if (IsAlbumId(playlistId))
        {
            pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("albums")));
            return true;
        }
        pageCacheService.ChangePlaylist(playlistId, SetSaved);
        if (isSaved) AddLibraryPlaylist(new HomeCard { Title = card.Title, Subtitle = card.Subtitle, ThumbnailUrl = card.ThumbnailUrl, Href = PlaylistUrl(playlistId), MediaKind = "playlist" });
        else RemoveLibraryPlaylist(playlistId);
        return true;

        Task SaveAsync() => accountActions.SetPlaylistSavedAsync(playlistId, isSaved);
        void SetSaved(CatalogPage page) => page.IsSaved = page.IsLiked = isSaved;
    }

    // Home and the library show the playlists of the account.
    private Task RedrawPlaylistsAsync() =>
        currentSection == "home" || currentSection == "library" && libraryTab == "playlists" ? RedrawPageAsync() : Task.CompletedTask;

    private void OnPlaylistDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (currentPage is { IsOwnPlaylist: true } page) AskToDeletePlaylist((Button)sender, YoutubeUrlHelper.ReadPlaylistId(page.Href), page.Title);
    }

    private void AskToDeletePlaylist(Button button, string playlistId, string title)
    {
        if (playlistId.Length == 0 || !button.IsLoaded) return;
        ConfirmFlyout.Show(button, $"delete \"{title}\"?", DeleteQuestionNote, "delete", settingsService.Settings.Window.FontFamily, DeleteAsync);

        async Task<string?> DeleteAsync()
        {
            try
            {
                if (!await playlistService.DeleteAsync(playlistId)) return "youtube did not delete it";
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("delete playlist", exception);
                return "youtube did not delete it";
            }
            await ForgetPlaylistAsync(playlistId);
            return null;
        }
    }

    // Takes a deleted playlist out of everything the app remembers.
    private async Task ForgetPlaylistAsync(string playlistId)
    {
        savedLibrary.OwnPlaylists?.RemoveAll(playlist => playlist.Id == playlistId);
        savedLibrary.Songs.Remove(playlistId);
        playlistOptions.RemoveAll(option => option.Id == playlistId);
        UpdatePlaylistIcon();
        RemoveLibraryPlaylist(playlistId);
        pageCacheService.InvalidatePlaylist(playlistId);
        if (account.PageUrl.Length > 0) pageCacheService.Invalidate(CacheKeyFor("profile", account.PageUrl));

        // The back button must not lead to it anymore.
        var routes = history.Where(route => YoutubeUrlHelper.ReadPlaylistId(route.Url) != playlistId).Reverse().ToList();
        history.Clear();
        foreach (var route in routes) history.Push(route);

        if (YoutubeUrlHelper.ReadPlaylistId(currentUrl) != playlistId)
        {
            await RedrawPlaylistsAsync();
            return;
        }
        if (isPlayerPageVisible) return;
        libraryTab = "playlists";
        await OpenNativePageAsync("library", LibraryUrlForTab(libraryTab), pushHistory: false);
    }

    // Stays red under the mouse too.
    private MenuFlyoutItem CreateDangerItem(string text)
    {
        var red = GetThemeBrush("LeafDangerBrush");
        var item = new MenuFlyoutItem { Text = text, Foreground = red };
        item.Resources["MenuFlyoutItemForegroundPointerOver"] = red;
        item.Resources["MenuFlyoutItemForegroundPressed"] = red;
        return item;
    }
}
