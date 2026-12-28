using Microsoft.UI.Xaml;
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
            ShowMenu(PlaylistButton, [MenuNote("play a song first")]);
            return;
        }
        if (!await LoadPlaylistOptionsAsync(videoId))
        {
            ShowMenu(PlaylistButton, [MenuNote("could not load your playlists")]);
            return;
        }
        var cleanup = new EventCleanup();
        ShowMenu(PlaylistButton, playlistOptions.Count == 0
            ? [MenuNote("you have no playlists yet")]
            : playlistOptions.Select(option => CreatePlaylistItem(option, videoId, cleanup)), cleanup);
    }

    private MenuFlyoutItemBase CreatePlaylistItem(PlaylistOption option, string videoId, EventCleanup cleanup)
    {
        var item = new ToggleMenuFlyoutItem { Text = option.Title, IsChecked = option.HasSong };
        item.Click += OnClicked;
        // The songs of the playlist can arrive while the menu is open.
        option.HasSongChanged += OnHasSongChanged;
        cleanup.Add(Unsubscribe);
        return item;

        async void OnClicked(object sender, RoutedEventArgs e) => await SetInPlaylistAsync(option, videoId, item.IsChecked);
        void OnHasSongChanged() => item.IsChecked = option.HasSong;
        void Unsubscribe()
        {
            item.Click -= OnClicked;
            option.HasSongChanged -= OnHasSongChanged;
        }
    }

    // Asks for a name next to the "New playlist" card.
    private void ShowNewPlaylistFlyout(Button card)
    {
        var name = new TextBox { PlaceholderText = "playlist name", MaxLength = 150, Foreground = GetThemeBrush("LeafTextBrush") };
        var note = new TextBlock { Text = "only you can see it", FontSize = 12, Foreground = GetThemeBrush("LeafMutedTextBrush"), TextWrapping = TextWrapping.Wrap };
        var create = new Button
        {
            Content = "create",
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = (Style)Application.Current.Resources["LeafFlyoutPresenterStyle"],
            Content = new StackPanel
            {
                Width = 240,
                Spacing = 8,
                Children =
                {
                    new Border { Child = name, Background = GetThemeBrush("LeafBackgroundBrush"), CornerRadius = new CornerRadius(10) },
                    note,
                    create,
                },
            },
        };

        async Task CreateAsync()
        {
            var title = name.Text.Trim();
            if (title.Length == 0 || !create.IsEnabled) return;
            create.IsEnabled = false;
            string id;
            try
            {
                id = await playlistService.CreateAsync(title);
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("new playlist", exception);
                note.Text = "youtube did not accept this";
                create.IsEnabled = true;
                return;
            }
            flyout.Hide();
            if (id.Length == 0)
            {
                // Without its id the app cannot add it by itself.
                savedLibrary.OwnPlaylists = null;
                pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("playlists")));
                if (currentSection == "library" && libraryTab == "playlists") RetryPage();
                return;
            }
            savedLibrary.Songs[id] = new PlaylistContent(DateTime.UtcNow, NewPlaylistText, []);
            savedLibrary.OwnPlaylists?.Insert(0, new OwnPlaylist(id, title));
            playlistOptions.Insert(0, new PlaylistOption(id, title, hasSong: false));
            AddLibraryPlaylist(new HomeCard { Title = title, Subtitle = NewPlaylistText, Href = PlaylistUrl(id), MediaKind = "playlist" });
            if (currentSection == "library" && libraryTab == "playlists") await RedrawPageAsync();
        }

        async void OnCreateClicked(object sender, RoutedEventArgs e) => await CreateAsync();

        async void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != Windows.System.VirtualKey.Enter) return;
            e.Handled = true;
            await CreateAsync();
        }

        void OnOpened(object? sender, object e) => name.Focus(FocusState.Programmatic);

        void OnClosed(object? sender, object e)
        {
            create.Click -= OnCreateClicked;
            name.KeyDown -= OnNameKeyDown;
            flyout.Opened -= OnOpened;
            flyout.Closed -= OnClosed;
        }

        create.Click += OnCreateClicked;
        name.KeyDown += OnNameKeyDown;
        FontHelper.Apply(flyout.Content, settingsService.Settings.Window.FontFamily);
        flyout.Opened += OnOpened;
        flyout.Closed += OnClosed;
        flyout.ShowAt(card);
    }

    private const string NewPlaylistText = "0 songs";

    private static string PlaylistUrl(string id) => "https://music.youtube.com/playlist?list=" + id;

    // Puts a playlist that was made or saved here into what the app knows, so the library is not loaded again.
    private void AddLibraryPlaylist(HomeCard card)
    {
        RemoveLibraryPlaylist(YoutubeUrlHelper.ReadPlaylistId(card.Href));
        savedLibrary.AddPlaylist(card);
        savedLibrary.Save();
        pageCacheService.Change(CacheKeyFor("library", LibraryUrlForTab("playlists")), Insert);

        void Insert(CatalogPage page)
        {
            if (page.Shelves.Count > 0) SavedLibrary.InsertCard(page.Shelves[0].Cards, card);
        }
    }

    private void RemoveLibraryPlaylist(string playlistId)
    {
        savedLibrary.RemovePlaylist(playlistId);
        savedLibrary.Save();
        pageCacheService.Change(CacheKeyFor("library", LibraryUrlForTab("playlists")), Remove);

        void Remove(CatalogPage page)
        {
            foreach (var shelf in page.Shelves) shelf.Cards.RemoveAll(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId);
        }
    }

    // Changes the saved pages the same way as YouTube changed the playlist. Song is null when only its id is known.
    private async Task ChangeSavedPlaylistAsync(string playlistId, string videoId, bool include, string setVideoId, NowPlaying? song)
    {
        var cardText = savedLibrary.CardTextOf(playlistId);
        pageCacheService.Change(CacheKeyFor("library", LibraryUrlForTab("playlists")), ChangeCard);
        if (include && (song is null || setVideoId.Length == 0))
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
                    Title = song!.Title,
                    Subtitle = song.Channel,
                    ThumbnailUrl = ResolveNowPlayingThumbnail(song),
                    Href = "https://music.youtube.com/watch?v=" + videoId + "&list=" + playlistId,
                    Duration = FormatTime(song.DurationSeconds),
                    SetVideoId = setVideoId,
                });
        }
    }

    private async Task SetInPlaylistAsync(PlaylistOption option, string videoId, bool include)
    {
        var song = lastNowPlaying?.VideoId == videoId ? lastNowPlaying : null;
        PlaylistEdit edit;
        try
        {
            edit = await playlistService.SetAsync(option.Id, videoId, include);
            if (edit.Refusal is { } refusal)
            {
                ErrorLog.Write($"playlist change refused, include: {include}, {refusal}", null);
                if (include && refusal.Contains(AlreadyInPlaylistText, StringComparison.OrdinalIgnoreCase)) MarkInPlaylist(option, videoId, true);
                ShowMenu(PlaylistButton, [MenuNote(refusal.Length > 0 ? option.Title + ": " + refusal.ToLowerInvariant() : "youtube did not change " + option.Title)]);
                return;
            }
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist change", exception);
            ShowMenu(PlaylistButton, [MenuNote("could not change " + option.Title)]);
            return;
        }
        MarkInPlaylist(option, videoId, include);
        await ChangeSavedPlaylistAsync(option.Id, videoId, include, edit.SetVideoId, song);
    }

    private void MarkInPlaylist(PlaylistOption option, string videoId, bool include)
    {
        playlistSongs.Set(option.Id, videoId, include);
        option.HasSong = include;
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
        try
        {
            List<PlaylistOption> options;
            if (savedLibrary.OwnPlaylists is not { } own)
            {
                options = await playlistService.LoadAsync(videoId);
                if (savedLibrary.IsReady) savedLibrary.OwnPlaylists = options.Select(option => new OwnPlaylist(option.Id, option.Title)).ToList();
            }
            else options = own.Select(playlist => new PlaylistOption(playlist.Id, playlist.Title, hasSong: false)).ToList();
            if (lastNowPlaying?.VideoId != videoId) return false;
            playlistOptions = options;
            UpdatePlaylistIcon();
            foreach (var option in options) _ = FindSongInPlaylistAsync(option, videoId);
            return true;
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist options", exception);
            return false;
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
            ShowMenu(QualityButton, [MenuNote("play something first")]);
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

    private static MenuFlyoutItem MenuNote(string text) => new() { Text = text, IsEnabled = false };

    private static void ShowMenu(FrameworkElement target, IEnumerable<MenuFlyoutItemBase> items, EventCleanup? cleanup = null)
    {
        var menu = new MenuFlyout
        {
            Placement = FlyoutPlacementMode.Top,
            MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["LeafMenuPresenterStyle"],
        };
        foreach (var item in items) menu.Items.Add(item);
        if (cleanup is not null) menu.Closed += OnClosed;
        menu.ShowAt(target);

        void OnClosed(object? sender, object e)
        {
            menu.Closed -= OnClosed;
            // Later, because the click that closed the menu can come after this.
            target.DispatcherQueue.TryEnqueue(cleanup.Run);
        }
    }
}
