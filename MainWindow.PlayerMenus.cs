using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace leaftube;

// The playlist and quality buttons in the player bar.
public sealed partial class MainWindow
{
    private readonly PlaylistService playlistService;
    private List<PlaylistOption> playlistOptions = [];
    private string playlistOptionsVideoId = "";

    private bool IsLoggedIn => !string.IsNullOrWhiteSpace(accountAvatarUrl) || !string.IsNullOrWhiteSpace(accountName);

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
        return item;
    }

    private async Task SetInPlaylistAsync(PlaylistOption option, string videoId, bool include)
    {
        try
        {
            if (!await playlistService.SetAsync(option.Id, videoId, include))
            {
                ErrorLog.Write($"playlist change refused, include: {include}", null);
                ShowMenu(PlaylistButton, [MenuNote("youtube did not change " + option.Title)]);
                return;
            }
        }
        catch (Exception exception) when (IsLoadFailure(exception))
        {
            ErrorLog.Write("playlist change", exception);
            ShowMenu(PlaylistButton, [MenuNote("could not change " + option.Title)]);
            return;
        }
        option.HasSong = include;
        UpdatePlaylistIcon();
        // The saved copy of that playlist's page is out of date now.
        pageCacheService.InvalidateAll();
    }

    private async Task<bool> LoadPlaylistOptionsAsync(string videoId)
    {
        try
        {
            if (YoutubeWebView.CoreWebView2 is not null)
                await innerTubeClient.CopyCookiesAsync(YoutubeWebView.CoreWebView2);
            var options = await playlistService.LoadAsync(videoId);
            if (lastNowPlaying?.VideoId != videoId) return false;
            playlistOptions = options;
            UpdatePlaylistIcon();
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
