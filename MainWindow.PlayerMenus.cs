using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace leaftube;

// The playlist and quality buttons in the player bar.
public sealed partial class MainWindow
{
    // How YouTube says that a song cannot be added a second time.
    private const string AlreadyInPlaylistText = "already in the playlist";

    private readonly PlaylistService playlistService;
    private readonly PlaylistSongs playlistSongs;
    private List<PlaylistOption> playlistOptions = [];
    private string playlistOptionsVideoId = "";

    private bool IsLoggedIn => innerTubeClient.Session.IsLoggedIn;

    private async void OnPlaylistClicked(object sender, RoutedEventArgs e)
    {
        if (!await EnsureLoggedInAsync()) return;
        var videoId = lastNowPlaying?.VideoId ?? "";
        if (videoId.Length == 0)
        {
            ShowNote(PlaylistButton, "play a song first");
            return;
        }
        if (!await LoadPlaylistOptionsAsync(videoId))
        {
            ShowNote(PlaylistButton, "could not load your playlists");
            return;
        }
        var menu = new CardMenu();
        AddPlaylists(menu, playlistOptions, videoId, TrackFor(lastNowPlaying!), PlaylistButton);
        menu.Show(PlaylistButton, position: null, settingsService.Settings.Window.FontFamily);
    }

    // The own playlists, with a check at the ones that have the song. Null when they could not be loaded.
    private void AddPlaylists(CardMenu menu, List<PlaylistOption>? options, string videoId, CatalogTrack song, Button button)
    {
        if (options is null || options.Count == 0)
        {
            menu.AddNote(options is null ? "could not load your playlists" : "you have no playlists yet");
            return;
        }
        menu.AddNote("add to playlist");
        var list = menu.AddList();
        foreach (var option in options) AddPlaylist(menu, list, option, videoId, song, button);
    }

    private void AddPlaylist(CardMenu menu, StackPanel list, PlaylistOption option, string videoId, CatalogTrack song, Button button)
    {
        var row = menu.AddTo(list, option.Title, OnClicked);
        OnHasSongChanged();
        // The songs of the playlist can arrive while the menu is open.
        option.HasSongChanged += OnHasSongChanged;
        menu.Cleanup.Add(Unsubscribe);

        async void OnClicked() => await SetInPlaylistAsync(option, videoId, song, !option.HasSong, button);
        void OnHasSongChanged() => row.IsChecked = option.HasSong;
        void Unsubscribe() => option.HasSongChanged -= OnHasSongChanged;
    }

    // Asks for a name next to the "New playlist" card.
    private void ShowNewPlaylistFlyout(Button card)
    {
        NameFlyout.Show(card, "", "create", PlaylistPrivacy.Choices, settingsService.Settings.Window.FontFamily, CreateAsync);

        async Task<string?> CreateAsync(string title, string privacy)
        {
            string id;
            try
            {
                id = await playlistService.CreateAsync(title, privacy);
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("new playlist", exception);
                return "youtube did not accept this";
            }
            await RememberNewPlaylistAsync(id, title);
            return null;
        }
    }

    private async Task RememberNewPlaylistAsync(string id, string title)
    {
        var isLibraryOpen = currentSection == PageKind.Library && libraryTab == PageTab.Playlists;
        if (id.Length == 0)
        {
            // Without its id the app cannot add it by itself.
            savedLibrary.OwnPlaylists = null;
            pageCacheService.Invalidate(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)));
            if (isLibraryOpen) RetryPage();
            return;
        }
        savedLibrary.Songs[id] = new PlaylistContent(DateTime.UtcNow, NewPlaylistText, []);
        savedLibrary.OwnPlaylists?.Insert(0, new OwnPlaylist(id, title));
        playlistOptions.Insert(0, new PlaylistOption(id, title, hasSong: false));
        AddLibraryPlaylist(new HomeCard { Title = title, Subtitle = NewPlaylistText, Href = PlaylistUrl(id), MediaKind = CardKind.Playlist });
        if (isLibraryOpen) await RedrawPageAsync();
    }

    private const string NewPlaylistText = "0 songs";

    private static string PlaylistUrl(string id) => MusicUrl.Playlist + id;

    // Puts a playlist that was made or saved here into what the app knows, so the library is not loaded again.
    private void AddLibraryPlaylist(HomeCard card)
    {
        RemoveLibraryPlaylist(YoutubeUrlHelper.ReadPlaylistId(card.Href));
        savedLibrary.AddPlaylist(card);
        savedLibrary.Save();
        pageCacheService.Change(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)), Insert);

        void Insert(CatalogPage page)
        {
            if (page.Shelves.Count > 0) SavedLibrary.InsertCard(page.Shelves[0].Cards, card);
        }
    }

    private void RemoveLibraryPlaylist(string playlistId)
    {
        savedLibrary.RemovePlaylist(playlistId);
        savedLibrary.Save();
        pageCacheService.Change(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)), Remove);

        void Remove(CatalogPage page)
        {
            foreach (var shelf in page.Shelves) shelf.Cards.RemoveAll(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId);
        }
    }

    // Changes the saved pages the same way as YouTube changed the playlist.
    private async Task ChangeSavedPlaylistAsync(string playlistId, string videoId, bool include, string setVideoId, CatalogTrack song)
    {
        var cardText = savedLibrary.CardTextOf(playlistId);
        pageCacheService.Change(CacheKeyFor(PageKind.Library, LibraryUrlForTab(PageTab.Playlists)), ChangeCard);
        if (include && setVideoId.Length == 0)
        {
            pageCacheService.InvalidatePlaylist(playlistId);
            return;
        }
        pageCacheService.ChangePlaylist(playlistId, ChangeSongs);
        if (YoutubeUrlHelper.ReadPlaylistId(currentUrl) == playlistId) await RedrawPageAsync();

        void ChangeCard(CatalogPage page)
        {
            foreach (var card in page.Shelves.SelectMany(shelf => shelf.Cards).Where(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId))
                card.Subtitle = cardText;
        }

        void ChangeSongs(CatalogPage page)
        {
            page.Subtitle = SongCount.Add(page.Subtitle, include ? 1 : -1);
            if (!include) page.Tracks.RemoveAll(track => YoutubeUrlHelper.ReadVideoId(track.Href) == videoId);
            // Without the end of the list, the song comes with the next part.
            else if (page.NextToken.Length == 0)
                page.Tracks.Insert(page.Tracks.FindLastIndex(track => track.SetVideoId.Length > 0) + 1, new CatalogTrack
                {
                    Title = song.Title,
                    Subtitle = song.Subtitle,
                    ThumbnailUrl = song.ThumbnailUrl,
                    Href = MusicUrl.Watch + videoId + "&list=" + playlistId,
                    Duration = song.Duration,
                    SetVideoId = setVideoId,
                });
        }
    }

    private async Task SetInPlaylistAsync(PlaylistOption option, string videoId, CatalogTrack song, bool include, Button button)
    {
        PlaylistEdit edit;
        try
        {
            edit = await playlistService.SetAsync(option.Id, videoId, include);
            if (edit.Refusal is { } refusal)
            {
                ErrorLog.Write($"playlist change refused, include: {include}, {refusal}", null);
                if (include && refusal.Contains(AlreadyInPlaylistText, StringComparison.OrdinalIgnoreCase)) MarkInPlaylist(option, videoId, true);
                ShowNote(button, refusal.Length > 0 ? option.Title + ": " + refusal.ToLowerInvariant() : "youtube did not change " + option.Title);
                return;
            }
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist change", exception);
            ShowNote(button, "could not change " + option.Title);
            return;
        }
        MarkInPlaylist(option, videoId, include);
        await ChangeSavedPlaylistAsync(option.Id, videoId, include, edit.SetVideoId, song);
    }

    private void MarkInPlaylist(PlaylistOption option, string videoId, bool include)
    {
        playlistSongs.Set(option.Id, videoId, include);
        option.HasSong = include;
        // The menu of a card has its own options, and the card can be the playing song.
        if (videoId == playlistOptionsVideoId && playlistOptions.Find(other => other.Id == option.Id) is { } playing) playing.HasSong = include;
        UpdatePlaylistIcon();
    }

    private async Task FindSongInPlaylistAsync(PlaylistOption option, string videoId)
    {
        try
        {
            if (option.HasSong || !await playlistSongs.ContainsAsync(option.Id, videoId)) return;
            option.HasSong = true;
            UpdatePlaylistIcon();
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("songs of a playlist", exception);
        }
    }

    private async Task<bool> LoadPlaylistOptionsAsync(string videoId)
    {
        if (await TryReadPlaylistOptionsAsync(videoId) is not { } options || lastNowPlaying?.VideoId != videoId) return false;
        playlistOptions = options;
        UpdatePlaylistIcon();
        foreach (var option in options) _ = FindSongInPlaylistAsync(option, videoId);
        return true;
    }

    // The own playlists. Null when they could not be loaded. Whether the song is in them is found out later.
    private async Task<List<PlaylistOption>?> TryReadPlaylistOptionsAsync(string videoId)
    {
        try
        {
            if (savedLibrary.OwnPlaylists is { } own) return own.Select(playlist => new PlaylistOption(playlist.Id, playlist.Title, hasSong: false)).ToList();
            var options = await playlistService.LoadAsync(videoId);
            if (savedLibrary.IsReady) savedLibrary.OwnPlaylists = options.Select(option => new OwnPlaylist(option.Id, option.Title)).ToList();
            return options;
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist options", exception);
            return null;
        }
    }

    // Lights the button when the new song is already in one of the playlists.
    private void RefreshPlaylistIcon()
    {
        var videoId = IsLoggedIn ? lastNowPlaying?.VideoId ?? "" : "";
        // Until the library is known, it is not known either which playlists still have the same songs.
        if (videoId.Length > 0 && !savedLibrary.IsReady || videoId == playlistOptionsVideoId) return;
        playlistOptionsVideoId = videoId;
        playlistOptions = [];
        UpdatePlaylistIcon();
        if (videoId.Length > 0) _ = LoadPlaylistOptionsAsync(videoId);
    }

    private void UpdatePlaylistIcon() =>
        PlaylistIcon.BrushKey = SwitchBrushKey(playlistOptions.Any(option => option.HasSong));

    private async void OnQualityClicked(object sender, RoutedEventArgs e)
    {
        var state = playerService is null ? null : await playerService.ReadQualityAsync();
        if (state is null || state.Levels.Count == 0)
        {
            ShowNote(QualityButton, "play something first");
            return;
        }
        var cleanup = new EventCleanup();
        ShowMenu(QualityButton, state.Levels.Append(VideoQuality.Auto).Select(level => CreateQualityItem(level, state, cleanup)), cleanup);
    }

    private MenuFlyoutItemBase CreateQualityItem(string level, VideoQualityState state, EventCleanup cleanup)
    {
        var isChosen = level == state.Chosen;
        var name = VideoQuality.NameOf(level);
        if (level == VideoQuality.Auto && isChosen && state.Playing.Length > 0)
            name += " (" + VideoQuality.NameOf(state.Playing) + ")";
        var item = new RadioMenuFlyoutItem { Text = name, IsChecked = isChosen, GroupName = "quality" };
        item.Click += OnClicked;
        cleanup.Add(Unsubscribe);
        return item;

        async void OnClicked(object sender, RoutedEventArgs e) => await SetPreferredQualityAsync(level);
        void Unsubscribe() => item.Click -= OnClicked;
    }

    private async Task SetPreferredQualityAsync(string level)
    {
        settingsService.Settings.YoutubeMusic.PreferredQuality = level;
        settingsService.Save();
        ShowPreferredQuality();
        if (playerService is not null) await playerService.SetQualityAsync(level);
    }

    private void ShowPreferredQuality()
    {
        if (QualityBox.Items.Count == 0)
        {
            foreach (var choice in VideoQuality.Choices)
                QualityBox.Items.Add(new ComboBoxItem { Content = choice.Name, Tag = choice.Id });
        }
        var preferred = settingsService.Settings.YoutubeMusic.PreferredQuality;
        QualityBox.SelectedItem = QualityBox.Items.OfType<ComboBoxItem>().FirstOrDefault(item => (string)item.Tag == preferred);
    }

    private async void OnPreferredQualityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isWebViewReady || QualityBox.SelectedItem is not ComboBoxItem { Tag: string level }) return;
        if (level == settingsService.Settings.YoutubeMusic.PreferredQuality) return;
        await SetPreferredQualityAsync(level);
    }

    // A short text at a button, or at the mouse after a right click.
    private void ShowNote(FrameworkElement target, string text, Windows.Foundation.Point? position = null)
    {
        var card = new CardMenu();
        card.AddNote(text);
        card.Show(target, position, settingsService.Settings.Window.FontFamily);
    }

    private static void ShowMenu(FrameworkElement target, IEnumerable<MenuFlyoutItemBase> items, EventCleanup cleanup)
    {
        var menu = new MenuFlyout
        {
            Placement = FlyoutPlacementMode.Top,
            MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["LeafMenuPresenterStyle"],
        };
        foreach (var item in items) menu.Items.Add(item);
        menu.Closed += OnClosed;
        menu.ShowAt(target);

        void OnClosed(object? sender, object e)
        {
            menu.Closed -= OnClosed;
            // Later, because the click that closed the menu can come after this.
            target.DispatcherQueue.TryEnqueue(cleanup.Run);
        }
    }
}
