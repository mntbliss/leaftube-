using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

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
        ShowMenu(PlaylistButton, playlistOptions.Count == 0
            ? [MenuNote("you have no playlists yet")]
            : playlistOptions.Select(option => CreatePlaylistItem(option, videoId)));
    }

    private MenuFlyoutItemBase CreatePlaylistItem(PlaylistOption option, string videoId)
    {
        var item = new ToggleMenuFlyoutItem { Text = option.Title, IsChecked = option.HasSong };
        item.Click += async (_, _) => await SetInPlaylistAsync(option, videoId, item.IsChecked);
        // The songs of the playlist can arrive while the menu is open.
        option.HasSongChanged += () => item.IsChecked = option.HasSong;
        return item;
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
                    new Border { Child = name, Background = GetThemeBrush("LeafPageBrush"), CornerRadius = new CornerRadius(10) },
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
            try
            {
                await playlistService.CreateAsync(title);
            }
            catch (Exception exception) when (IsLoadFailure(exception))
            {
                ErrorLog.Write("new playlist", exception);
                note.Text = "youtube did not accept this";
                create.IsEnabled = true;
                return;
            }
            flyout.Hide();
            pageCacheService.Invalidate(CacheKeyFor("library", LibraryUrlForTab("playlists")));
            // Shows the new playlist, unless another page was opened meanwhile.
            if (currentSection == "library" && libraryTab == "playlists") RetryPage();
            await LoadLibraryPlaylistsAsync();
        }

        create.Click += async (_, _) => await CreateAsync();
        name.KeyDown += async (_, args) =>
        {
            if (args.Key != Windows.System.VirtualKey.Enter) return;
            args.Handled = true;
            await CreateAsync();
        };
        FontHelper.Apply(flyout.Content, settingsService.Settings.Window.FontFamily);
        flyout.Opened += (_, _) => name.Focus(FocusState.Programmatic);
        flyout.ShowAt(card);
    }

    private async Task SetInPlaylistAsync(PlaylistOption option, string videoId, bool include)
    {
        try
        {
            if (await playlistService.SetAsync(option.Id, videoId, include) is { } refusal)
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
        // The saved copy of that playlist's page is out of date now.
        pageCacheService.InvalidateAll();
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
            var options = await playlistService.LoadAsync(videoId);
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
        if (videoId == playlistOptionsVideoId) return;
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
        ShowMenu(QualityButton, state.Levels.Append(VideoQuality.Auto).Select(level => CreateQualityItem(level, state)));
    }

    private MenuFlyoutItemBase CreateQualityItem(string level, VideoQualityState state)
    {
        var isChosen = level == state.Chosen;
        var name = VideoQuality.NameOf(level);
        if (level == VideoQuality.Auto && isChosen && state.Playing.Length > 0)
            name += " (" + VideoQuality.NameOf(state.Playing) + ")";
        var item = new RadioMenuFlyoutItem { Text = name, IsChecked = isChosen, GroupName = "quality" };
        item.Click += async (_, _) => await SetPreferredQualityAsync(level);
        return item;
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

    private static void ShowMenu(FrameworkElement target, IEnumerable<MenuFlyoutItemBase> items)
    {
        var menu = new MenuFlyout
        {
            Placement = FlyoutPlacementMode.Top,
            MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["LeafMenuPresenterStyle"],
        };
        foreach (var item in items) menu.Items.Add(item);
        menu.ShowAt(target);
    }
}
