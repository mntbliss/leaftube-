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
    private const string LinkCopiedText = "link copied (´• ω •`)";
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
                if (kind is CardKind.Song or CardKind.Video) await ShowSongActionsAsync(button, position, TrackFor(card));
                else if (kind is CardKind.Playlist or CardKind.Album) await ShowListActionsAsync(button, position, card, isAlbum: kind == CardKind.Album);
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
            ShowNote(button, "log in to like and save songs", position);
            return;
        }
        // Only the first time this asks YouTube.
        var options = await TryReadPlaylistOptionsAsync(videoId);
        var menu = new CardMenu();
        var isLiked = false;
        var isSaved = false;
        var like = new CardMenuIcon("like");
        var save = new CardMenuIcon("bookmark");
        like.Clicked = OnLikeClicked;
        save.Clicked = OnSaveClicked;
        ShowStates();
        menu.AddIcons(like, save, CreateLinkIcon(menu, button, videoId));
        menu.AddDivider();
        AddPlaylists(menu, options, videoId, song, button);
        foreach (var option in options ?? []) _ = FindSongInPlaylistAsync(option, videoId);

        // Only the songs of the open playlist have a place in it. The ones YouTube suggests below them do not.
        if (currentPage is { IsOwnPlaylist: true } page && song.SetVideoId.Length > 0 && page.Tracks.Contains(song) && !IsInsideQueue(button))
        {
            var playlistId = YoutubeUrlHelper.ReadPlaylistId(page.Href);
            var option = options?.Find(option => option.Id == playlistId) ?? new PlaylistOption(playlistId, page.Title, hasSong: true);
            menu.AddDivider();
            menu.AddRow("remove from this playlist", OnRemoveClicked, "LeafDangerBrush");

            async void OnRemoveClicked() => await SetInPlaylistAsync(option, videoId, song, include: false, button);
        }
        menu.Show(button, position, settingsService.Settings.Window.FontFamily);
        // It can be changed on a phone meanwhile.
        await LoadSongStateAsync(videoId);
        ShowStates();

        void ShowStates()
        {
            isLiked = KnownLike(videoId) == true;
            isSaved = savedSongs.TryGetValue(videoId, out var isKnownSaved) ? isKnownSaved : song.IsSavedSong == true;
            like.Show(isLiked ? "unlike" : "like", SwitchBrushKey(isLiked));
            save.Show(isSaved ? "remove from library songs" : "save to library songs", SwitchBrushKey(isSaved));
        }

        async void OnLikeClicked(object sender, RoutedEventArgs e)
        {
            var change = SetSongLikedAsync(button, videoId, !isLiked, song);
            ShowStates();
            await change;
            ShowStates();
        }

        async void OnSaveClicked(object sender, RoutedEventArgs e)
        {
            var change = SetSongSavedAsync(button, videoId, !isSaved, song);
            ShowStates();
            await change;
            ShowStates();
        }
    }

    private CardMenuIcon CreateLinkIcon(CardMenu menu, Button button, string id, string note = "")
    {
        var link = new CardMenuIcon("link") { Clicked = OnClicked };
        link.Show("share", "LeafButtonBrush");
        return link;

        void OnClicked(object sender, RoutedEventArgs e)
        {
            menu.Hide();
            ShowShareMenu(button, id, note);
        }
    }

    // Every share icon opens this. It takes the id of a song or playlist, or a link.
    private void ShowShareMenu(Button button, string id, string note = "")
    {
        if (!button.IsLoaded) return;
        var (youtubeUrl, leafUrl) = MediaIdHelper.BuildUrls(id);
        var menu = new CardMenu();
        if (note.Length > 0) menu.AddNote(note);
        menu.AddRow("copy youtube link", OnYoutubeClicked);
        if (leafUrl.Length > 0) menu.AddRow("copy leaftube link", OnLeafClicked);
        menu.Show(button, position: null, settingsService.Settings.Window.FontFamily);

        void OnYoutubeClicked() => Copy(youtubeUrl);
        void OnLeafClicked() => Copy(leafUrl);
        void Copy(string url)
        {
            CopyText(url);
            if (button.IsLoaded) ShowNote(button, LinkCopiedText);
        }
    }

    private void OnPlaylistLinkClicked(object sender, RoutedEventArgs e)
    {
        if (currentPage is not { } page) return;
        var playlistId = page.PlaylistId.Length > 0 ? page.PlaylistId : YoutubeUrlHelper.ReadPlaylistId(page.Href);
        if (playlistId.Length == 0) return;
        ShowShareMenu((Button)sender, playlistId, page.Privacy == PlaylistPrivacy.Private ? "this playlist is private, so the link only opens for you" : "");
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
            ShowNote(button, "log in to save playlists", position);
            return;
        }
        if (isAlbum || IsAlbumId(playlistId))
        {
            await ShowAlbumActionsAsync(button, position, card);
            return;
        }
        if (await TryReadPlaylistOptionsAsync(lastNowPlaying?.VideoId is { Length: > 0 } videoId ? videoId : AnyVideoId) is not { } options)
        {
            ShowNote(button, "could not load your playlists", position);
            return;
        }
        var menu = new CardMenu();
        if (options.Exists(option => option.Id == playlistId))
        {
            menu.AddIcons(CreateLinkIcon(menu, button, playlistId, "a private playlist only opens for you"));
            menu.AddDivider();
            menu.AddRow("rename playlist", OnRenameClicked);
            menu.AddDivider();
            menu.AddRow("delete (be careful! (´;ω;`))", OnDeleteClicked, "LeafDangerBrush");
        }
        else
        {
            var isSaved = savedLibrary.Playlists.Exists(saved => YoutubeUrlHelper.ReadPlaylistId(saved.Href) == playlistId);
            var save = new CardMenuIcon("bookmark") { Clicked = OnSaveClicked };
            save.Show(isSaved ? "remove from library" : "save to library", SwitchBrushKey(isSaved));
            menu.AddIcons(save, CreateLinkIcon(menu, button, playlistId));

            async void OnSaveClicked(object sender, RoutedEventArgs e)
            {
                // The page is drawn again without this card, so the menu cannot stay.
                menu.Hide();
                if (await SetListSavedAsync(button, playlistId, card, !isSaved, ShowNothing)) await RedrawPlaylistsAsync();
            }

            void ShowNothing(bool isOn)
            {
            }
        }
        menu.Show(button, position, settingsService.Settings.Window.FontFamily);

        void OnRenameClicked() => ShowRenameFlyout(button, playlistId, card.Title);
        void OnDeleteClicked() => AskToDeletePlaylist(button, playlistId, card.Title);
    }

    private void ShowRenameFlyout(Button button, string playlistId, string oldTitle)
    {
        if (!button.IsLoaded) return;
        NameFlyout.Show(button, oldTitle, "rename", [], settingsService.Settings.Window.FontFamily, RenameAsync);

        async Task<string?> RenameAsync(string title, string choice)
        {
            if (title == oldTitle) return null;
            try
            {
                if (await playlistService.RenameAsync(playlistId, title) is not null) return "youtube did not rename it";
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("rename playlist", exception);
                return "youtube did not rename it";
            }
            await RememberNameAsync(playlistId, title);
            return null;
        }
    }

    // Changes the name everywhere the app remembers it, so nothing is loaded again.
    private async Task RememberNameAsync(string playlistId, string title)
    {
        savedLibrary.RenamePlaylist(playlistId, title);
        foreach (var option in playlistOptions.Where(option => option.Id == playlistId)) option.Title = title;
        pageCacheService.Change(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)), RenameCards);
        pageCacheService.ChangePlaylist(playlistId, RenamePage);
        if (currentPage is { } page) RenameCards(page);
        await RedrawPlaylistsAsync();

        void RenamePage(CatalogPage page) => page.Title = title;
        void RenameCards(CatalogPage page)
        {
            foreach (var card in page.Shelves.SelectMany(shelf => shelf.Cards).Where(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId))
                card.Title = title;
        }
    }

    // Whether an album is saved, and the id that saves it, are only on its page.
    private async Task ShowAlbumActionsAsync(Button button, Point? position, HomeCard card)
    {
        CatalogPage? page = null;
        var menu = new CardMenu();
        var save = new CardMenuIcon("bookmark");
        save.Clicked = OnSaveClicked;
        save.Show("save to library", "LeafButtonInactiveBrush", isEnabled: false);
        menu.AddIcons(save, CreateLinkIcon(menu, button, YoutubeUrlHelper.CanonicalizeHref(card.Href)));
        menu.Show(button, position, settingsService.Settings.Window.FontFamily);
        page = await LoadListPageAsync(card.Href);
        ShowState();

        void ShowState()
        {
            if (page is null) save.Show("could not load this album", "LeafButtonInactiveBrush", isEnabled: false);
            else save.Show(page.IsSaved ? "remove from library" : "save to library", SwitchBrushKey(page.IsSaved));
        }

        async void OnSaveClicked(object sender, RoutedEventArgs e)
        {
            if (page is not { } album) return;
            if (await SetListSavedAsync(button, album.PlaylistId, card, !album.IsSaved, Show))
                pageCacheService.Set(CacheKeyFor(YoutubeUrlHelper.SectionForUrl(album.RequestedHref), album.RequestedHref), album);
            ShowState();

            void Show(bool isSaved)
            {
                album.IsSaved = album.IsLiked = isSaved;
                ShowState();
            }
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
    private async Task<bool> SetListSavedAsync(Button button, string playlistId, HomeCard card, bool isSaved, Action<bool> show)
    {
        return playlistId.Length > 0 && await SwitchAsync(button, "save " + playlistId, isSaved, show, SaveAsync);

        async Task<string?> SaveAsync(bool isOn)
        {
            await accountActions.SetPlaylistSavedAsync(playlistId, isOn);
            if (IsAlbumId(playlistId)) pageCacheService.Invalidate(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Albums)));
            else RememberSaved(isOn);
            return null;
        }

        void RememberSaved(bool isOn)
        {
            pageCacheService.ChangePlaylist(playlistId, SetSaved);
            if (isOn) AddLibraryPlaylist(new HomeCard { Title = card.Title, Subtitle = card.Subtitle, ThumbnailUrl = card.ThumbnailUrl, Href = PlaylistUrl(playlistId), MediaKind = CardKind.Playlist });
            else RemoveLibraryPlaylist(playlistId);

            void SetSaved(CatalogPage page) => page.IsSaved = page.IsLiked = isOn;
        }
    }

    // Home and the library show the playlists of the account.
    private Task RedrawPlaylistsAsync() =>
        currentSection == PageKind.Home || currentSection == PageKind.Library && libraryTab == PageTab.Playlists ? RedrawPageAsync() : Task.CompletedTask;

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
        if (account.PageUrl.Length > 0) pageCacheService.Invalidate(CacheKeyFor(PageKind.Profile, account.PageUrl));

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
        libraryTab = PageTab.Playlists;
        await OpenNativePageAsync(PageKind.Library, LibraryUrlForTab(libraryTab), pushHistory: false);
    }
}
