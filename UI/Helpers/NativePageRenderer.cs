using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

internal sealed class NativePageActions
{
    public RoutedEventHandler? PlaylistSaveHandler { get; init; }
    // Not set on the page of the signed-in account, which has no subscribe button.
    public RoutedEventHandler? SubscribeHandler { get; init; }
    public RoutedEventHandler? ProfileTabHandler { get; init; }
    public RoutedEventHandler? PlaylistDeleteHandler { get; init; }
    public RoutedEventHandler? PlaylistLinkHandler { get; init; }
    public Action<Button, CatalogTrack>? PlaylistDragBinder { get; init; }
    public string ProfileTab { get; init; } = PageTab.All;
    public string? HomeGreeting { get; init; }
    // A file that home shows instead of the channel banner. Empty shows the banner.
    public string OwnHomePicture { get; init; } = "";
    public double HomePictureOpacity { get; init; } = 1;
    public double ChannelPictureOpacity { get; init; } = 1;
    // Behind the scrolling page. Channel pages show their picture there.
    public Panel? Backdrop { get; init; }
    // In front of the scrolling page. The tabs of a channel stay there while their own place is scrolled away.
    public Panel? Overlay { get; init; }
    public bool ShowHomePlaylists { get; init; }
    public bool ShowRecommendations { get; init; } = true;
    public string EmptyText { get; init; } = "";
    public string? FontFamily { get; init; }
}

internal sealed class NativePageRenderer
{
    private const int ChannelPictureWidth = 1920;
    // Two of them are on each side of the avatar.
    private static readonly string[] ProfileTabs = [PageTab.All, PageTab.Videos, PageTab.Playlists, PageTab.Albums];
    private const double ProfileTabWidth = 92;
    private const double ProfileTabHeight = 34;
    private const double ProfileTabSpacing = 8;
    private const string TrackGridTag = "playlist-track-grid";
    private const string LibraryGridTag = "library-grid";
    private const int TrackColumns = 5;
    private const double TrackSpacing = 8;
    private const int CubeColumns = 6;

    private readonly HomeShelfRenderer shelfRenderer = new();

    public HomeShelfRenderer ShelfRenderer => shelfRenderer;

    private readonly EventCleanup pageCleanup = new();
    // The lists of a channel page change without the rest of the page.
    private readonly EventCleanup profileBodyCleanup = new();

    // Everything the old page subscribed is let go before the new one is drawn.
    private void ClearPage(StackPanel host)
    {
        profileBodyCleanup.Run();
        pageCleanup.Run();
        shelfRenderer.Cleanup = pageCleanup;
        host.Children.Clear();
        // They would keep the last channel page in memory.
        profile = null;
        profileTabs.Clear();
    }

    // For when the window closes.
    public void Close(StackPanel host) => ClearPage(host);

    public void RenderSkeleton(StackPanel host, Func<string, Brush> getBrush)
    {
        ClearPage(host);
        for (var shelfIndex = 0; shelfIndex < 3; shelfIndex++)
        {
            var section = new StackPanel { Spacing = 20 };
            section.Children.Add(new Border
            {
                Width = 140,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                Background = getBrush("LeafSurfaceBrush"),
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Margin = new Thickness(6, 0, 0, 6) };
            for (var cardIndex = 0; cardIndex < 5; cardIndex++)
            {
                row.Children.Add(new Border
                {
                    Width = 156,
                    Height = 156,
                    CornerRadius = new CornerRadius(20),
                    Background = getBrush("LeafSurfaceBrush"),
                });
            }
            section.Children.Add(row);
            host.Children.Add(section);
        }
    }

    // The tabs stay, so another one can be opened.
    public void RenderFailure(
        StackPanel host,
        string section,
        string libraryTab,
        string searchTab,
        Func<string, Brush> getBrush,
        RoutedEventHandler libraryTabHandler,
        RoutedEventHandler searchTabHandler,
        string text,
        string report,
        Action retry,
        Action<string> copy)
    {
        ClearPage(host);
        if (section == PageKind.Library) host.Children.Add(CreateLibraryTabs(libraryTab, getBrush, libraryTabHandler));
        if (section == PageKind.Search) host.Children.Add(CreateSearchTabs(new CatalogPage(), searchTab, getBrush, searchTabHandler));
        host.Children.Add(PageMessage.CreateFailure(text, report, getBrush, retry, copy, pageCleanup));
    }

    public void RenderBrowse(
        StackPanel host,
        CatalogPage page,
        string libraryTab,
        Func<string, Brush> getBrush,
        Func<HomeCard, Button> createCard,
        RoutedEventHandler trackClickHandler,
        PointerEventHandler shelfWheelHandler,
        RoutedEventHandler libraryTabHandler,
        string searchTab = PageTab.All,
        RoutedEventHandler? searchTabHandler = null,
        NativePageActions? actions = null,
        bool animate = true)
    {
        RenderPage(host, page, libraryTab, getBrush, createCard, trackClickHandler, shelfWheelHandler, libraryTabHandler, searchTab, searchTabHandler, actions, animate);
        shelfRenderer.IsOnPicture = false;
        if (page.Kind is PageKind.Library or PageKind.Search or PageKind.Detail && page.Tracks.Count == 0 && page.Shelves.All(shelf => shelf.Cards.Count == 0))
            host.Children.Add(PageMessage.CreateEmpty(actions?.EmptyText ?? "", getBrush));
    }

    private void RenderPage(
        StackPanel host,
        CatalogPage page,
        string libraryTab,
        Func<string, Brush> getBrush,
        Func<HomeCard, Button> createCard,
        RoutedEventHandler trackClickHandler,
        PointerEventHandler shelfWheelHandler,
        RoutedEventHandler libraryTabHandler,
        string searchTab,
        RoutedEventHandler? searchTabHandler,
        NativePageActions? actions,
        bool animate)
    {
        ClearPage(host);
        var isProfile = page.Kind == PageKind.Profile || YoutubeUrlHelper.SectionForUrl(page.Href ?? "") == PageKind.Profile;
        var bannerUrl = "";
        // Artists have no separate banner. Their picture is one.
        if (isProfile) bannerUrl = page.BannerUrl.Length > 0 ? page.BannerUrl : page.ThumbnailUrl;
        else if (page.Kind == PageKind.Home && actions is { HomePictureOpacity: > 0 })
            bannerUrl = actions.OwnHomePicture.Length > 0 ? actions.OwnHomePicture : actions.HomeGreeting is not null ? page.BannerUrl : "";
        if (bannerUrl.Length > 0 && !isProfile)
        {
            shelfRenderer.IsOnPicture = true;
            getBrush = ForPicture(getBrush);
        }
        if (page.Kind == PageKind.Home && actions is not null && (actions.HomeGreeting is not null || bannerUrl.Length > 0))
        {
            // Without an account there is no greeting, but the user's own picture still shows.
            var header = actions.HomeGreeting is null ? new Grid() : CreateHomeHeader(page, actions, getBrush, createCard, shelfWheelHandler);
            host.Children.Add(WithBanner(host, bannerUrl, actions.HomePictureOpacity, header));
        }
        if (page.Kind == PageKind.Library)
            host.Children.Add(CreateLibraryTabs(libraryTab, getBrush, libraryTabHandler));
        if (page.Kind == PageKind.Search)
            host.Children.Add(CreateSearchTabs(page, searchTab, getBrush, searchTabHandler));

        if (isProfile)
        {
            var picture = Uri.TryCreate(bannerUrl, UriKind.Absolute, out var pictureUri)
                ? new Microsoft.UI.Xaml.Media.Imaging.BitmapImage { DecodePixelWidth = ChannelPictureWidth, UriSource = pictureUri }
                : null;
            shelfRenderer.IsOnPicture = picture is not null;
            var textBrush = picture is null ? getBrush : ForPicture(getBrush);
            var header = CreateProfileHeader(page, getBrush, actions, host.Padding, picture, animate);
            if (picture is not null && actions?.Backdrop is { } backdrop) PagePicture.Attach(backdrop, picture, actions.ChannelPictureOpacity, pageCleanup);
            host.Children.Add(header);
            var body = new StackPanel { Spacing = host.Spacing };
            profile = new ProfileView(body, page, getBrush, textBrush, createCard, shelfWheelHandler, picture is not null, actions?.EmptyText ?? "");
            DrawProfileBody(actions?.ProfileTab ?? PageTab.All);
            host.Children.Add(body);
            return;
        }

        if (page.Kind == PageKind.Home && actions is { ShowRecommendations: false }) return;

        if (page.Kind is PageKind.Detail or PageKind.Player)
            host.Children.Add(CreateDetailHeader(page, getBrush, actions));

        if (page.Kind == PageKind.Search)
        {
            foreach (var shelf in page.Shelves)
            {
                host.Children.Add(CreateShelfTitle(shelf.Title, getBrush));
                host.Children.Add(CreateCubeGrid(shelf.Cards, createCard));
            }
            if (page.Shelves.Count == 0 && page.Tracks.Count > 0)
                host.Children.Add(CreateCubeGrid(ToCards(page.Tracks), createCard));
            return;
        }

        if ((HomeShelfRenderer.IsPlaylistPage(page) || HomeShelfRenderer.IsAlbumPage(page)) && page.Tracks.Count > 0)
        {
            host.Children.Add(CreatePlaylistTrackGrid(page.Tracks, getBrush, trackClickHandler, actions?.PlaylistDragBinder, animate));
        }
        else if (page.Tracks.Count > 0)
        {
            host.Children.Add(CreateCubeGrid(ToCards(page.Tracks), createCard));
        }

        if (page.Kind == PageKind.Library)
        {
            foreach (var shelf in page.Shelves)
            {
                if (page.Shelves.Count > 1)
                    host.Children.Add(CreateShelfTitle(shelf.Title, getBrush));
                var grid = CreateCubeGrid(shelf.Cards, createCard);
                grid.Tag = LibraryGridTag;
                host.Children.Add(grid);
            }
            return;
        }

        if (page.Shelves.Count > 0 && (page.Kind is not PageKind.Detail || page.Tracks.Count == 0))
        {
            var shelvesHost = new StackPanel { Spacing = HomeShelfRenderer.TitleSpacing };
            shelfRenderer.Render(
                shelvesHost,
                page.Shelves,
                getBrush,
                createCard,
                shelfWheelHandler,
                MotionHelper.DropIn);
            host.Children.Add(shelvesHost);
        }
    }

    // The open channel page, to draw its lists again for another tab. Null on other pages.
    private ProfileView? profile;
    private readonly List<Border> profileTabs = [];

    private sealed record ProfileView(
        StackPanel Body,
        CatalogPage Page,
        Func<string, Brush> GetBrush,
        Func<string, Brush> GetTextBrush,
        Func<HomeCard, Button> CreateCard,
        PointerEventHandler WheelHandler,
        bool HasPicture,
        string EmptyText);

    // The lists below the tabs of the channel page. Null on other pages.
    public StackPanel? ProfileBody => profile?.Body;

    public void DrawProfileBody(string tab)
    {
        if (profile is not { } open) return;
        profileBodyCleanup.Run();
        shelfRenderer.Cleanup = profileBodyCleanup;
        open.Body.Children.Clear();
        shelfRenderer.IsOnPicture = open.HasPicture;
        RenderProfileBody(open.Body, open.Page, open.GetTextBrush, open.CreateCard, open.WheelHandler, tab);
        shelfRenderer.IsOnPicture = false;
        if (open.Body.Children.Count == 0) open.Body.Children.Add(PageMessage.CreateEmpty(open.EmptyText, open.GetTextBrush));
    }

    public void ShowOpenProfileTab(string tab)
    {
        if (profile is not { } open) return;
        foreach (var button in profileTabs) ShowProfileTab(button, isOpen: Equals(button.Tag, tab), open.GetBrush);
    }

    private void RenderProfileBody(
        StackPanel host,
        CatalogPage page,
        Func<string, Brush> getBrush,
        Func<HomeCard, Button> createCard,
        PointerEventHandler shelfWheelHandler,
        string profileTab)
    {
        var showPlaylists = string.Equals(profileTab, PageTab.Playlists, StringComparison.OrdinalIgnoreCase);
        if (showPlaylists)
        {
            var playlistShelves = page.Shelves.Where(IsPlaylistShelf).ToList();
            var playlistCards = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                string.Equals(card.MediaKind, CardKind.Playlist, StringComparison.OrdinalIgnoreCase)
                || (card.Href ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)).ToList();
            if (playlistShelves.Count > 0)
            {
                var shelvesHost = new StackPanel { Spacing = HomeShelfRenderer.TitleSpacing };
                shelfRenderer.Render(shelvesHost, playlistShelves, getBrush, createCard, shelfWheelHandler, MotionHelper.DropIn);
                host.Children.Add(shelvesHost);
            }
            else if (playlistCards.Count > 0)
            {
                host.Children.Add(CreateCubeGrid(playlistCards, createCard));
            }
            return;
        }

        if (profileTab == PageTab.Albums)
        {
            var albumShelves = page.Shelves.Where(IsAlbumShelf).ToList();
            if (albumShelves.Count == 0) return;
            var albumsHost = new StackPanel { Spacing = HomeShelfRenderer.TitleSpacing };
            shelfRenderer.Render(albumsHost, albumShelves, getBrush, createCard, shelfWheelHandler, MotionHelper.DropIn);
            host.Children.Add(albumsHost);
            return;
        }

        // Without the list from youtube.com, the few videos that YouTube Music shows are better than none.
        var videos = page.Uploads.Count > 0 ? page.Uploads : page.Shelves.Where(IsVideoShelf).SelectMany(shelf => shelf.Cards).ToList();
        if (profileTab == PageTab.Videos)
        {
            if (videos.Count == 0) return;
            var grid = CreateCubeGrid(videos, createCard);
            grid.Tag = LibraryGridTag;
            host.Children.Add(grid);
            return;
        }

        if (page.Uploads.Count > 0 && !page.Shelves.Any(IsVideoShelf))
        {
            host.Children.Add(CreateShelfTitle("Latest videos", getBrush));
            host.Children.Add(CreateCubeGrid(page.Uploads.Take(CubeColumns).ToList(), createCard));
        }

        if (page.Tracks.Count > 0)
            host.Children.Add(CreateCubeGrid(ToCards(page.Tracks), createCard));

        var videoShelves = page.Shelves.Where(shelf => !IsPlaylistShelf(shelf) && !IsAlbumShelf(shelf)).ToList();
        if (videoShelves.Count > 0)
        {
            foreach (var shelf in videoShelves)
            {
                host.Children.Add(CreateShelfTitle(shelf.Title, getBrush));
                host.Children.Add(CreateCubeGrid(shelf.Cards, createCard));
            }
        }
        else if (page.Tracks.Count == 0)
        {
            var leftover = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                card.MediaKind is not (CardKind.Playlist or CardKind.Album)).ToList();
            if (leftover.Count > 0)
                host.Children.Add(CreateCubeGrid(leftover, createCard));
        }
    }

    private static List<HomeCard> ToCards(IEnumerable<CatalogTrack> tracks) => tracks.Select(track => new HomeCard
    {
        Title = track.Title,
        Subtitle = track.Subtitle,
        ThumbnailUrl = track.ThumbnailUrl,
        Href = track.Href,
        MediaKind = HomeShelfRenderer.ResolveMediaKind(new HomeCard { Href = track.Href }),
    }).ToList();

    public static TextBlock CreateShelfTitle(string title, Func<string, Brush> getBrush) => new()
    {
        Text = title,
        FontSize = 15,
        Foreground = getBrush("LeafMutedTextBrush"),
    };

    // The videos of a channel, not the ones its owner listens to ("Videos on repeat").
    private static bool IsVideoShelf(HomeShelf shelf) => shelf.Title.Equals("videos", StringComparison.OrdinalIgnoreCase);

    // Also singles and EPs.
    private static bool IsAlbumShelf(HomeShelf shelf) =>
        shelf.Cards.Count > 0 && !IsPlaylistShelf(shelf) && shelf.Cards.All(card => HomeShelfRenderer.ResolveMediaKind(card) == CardKind.Album);

    private static bool IsPlaylistShelf(HomeShelf shelf)
    {
        if ((shelf.Title ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)) return true;
        return shelf.Cards.Count > 0 && shelf.Cards.All(card =>
            string.Equals(card.MediaKind, CardKind.Playlist, StringComparison.OrdinalIgnoreCase)
            || (card.Href ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)
            || (card.Href ?? "").Contains("/browse/VL", StringComparison.OrdinalIgnoreCase));
    }

    private StackPanel CreatePlaylistTrackGrid(
        IReadOnlyList<CatalogTrack> tracks,
        Func<string, Brush> getBrush,
        RoutedEventHandler trackClickHandler,
        Action<Button, CatalogTrack>? dragBinder,
        bool animate)
    {
        var grid = new StackPanel { Spacing = 10, Margin = new Thickness(0, 4, 8, 24) };
        for (var index = 0; index < tracks.Count; index++)
        {
            var button = CreateTrackButton(tracks[index], index, getBrush, trackClickHandler, dragBinder);
            AddToRows(grid, TrackColumns, TrackSpacing, button);
            if (animate) MotionHelper.DropIn(button, 24 + index / TrackColumns * TrackColumns * 12);
        }
        grid.Tag = TrackGridTag;
        return grid;
    }

    private Button CreateTrackButton(CatalogTrack track, int index, Func<string, Brush> getBrush, RoutedEventHandler clickHandler, Action<Button, CatalogTrack>? dragBinder)
    {
        var button = shelfRenderer.CreatePlaylistTrackCard(track, index, getBrush, clickHandler);
        dragBinder?.Invoke(button, track);
        return button;
    }

    // Adds the next songs of a long playlist below the ones that are shown.
    public void AppendTracks(
        StackPanel host,
        IReadOnlyList<CatalogTrack> tracks,
        int firstIndex,
        Func<string, Brush> getBrush,
        RoutedEventHandler clickHandler,
        Action<Button, CatalogTrack>? dragBinder)
    {
        if (host.Children.OfType<StackPanel>().FirstOrDefault(panel => Equals(panel.Tag, TrackGridTag)) is not { } grid) return;
        for (var index = 0; index < tracks.Count; index++)
            AddToRows(grid, TrackColumns, TrackSpacing, CreateTrackButton(tracks[index], firstIndex + index, getBrush, clickHandler, dragBinder));
    }

    // The same for the library.
    public void AppendCards(StackPanel host, IReadOnlyList<HomeCard> cards, Func<HomeCard, Button> createCard)
    {
        if ((ProfileBody ?? host).Children.OfType<StackPanel>().LastOrDefault(panel => Equals(panel.Tag, LibraryGridTag)) is not { } grid) return;
        foreach (var card in cards)
            AddToRows(grid, CubeColumns, HomeShelfRenderer.CardSpacing, createCard(card));
    }

    private static void AddToRows(StackPanel grid, int columns, double spacing, Button button)
    {
        // Cards without a line of text below them are shorter than the others in their row.
        button.VerticalAlignment = VerticalAlignment.Top;
        if (grid.Children.LastOrDefault() is not StackPanel row || row.Children.Count >= columns)
        {
            row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
            grid.Children.Add(row);
        }
        row.Children.Add(button);
    }

    public static void ShowSaved(Button save, bool isSaved)
    {
        if (save.Content is leaftube.LeafIcon icon) icon.BrushKey = isSaved ? "LeafAccentBrush" : "LeafButtonInactiveBrush";
        ToolTipService.SetToolTip(save, isSaved ? "saved" : "save");
    }

    // The button shows what a click does.
    public static void ShowSubscribed(Button follow, bool isSubscribed)
    {
        if (follow.Content is leaftube.LeafIcon icon) icon.Icon = isSubscribed ? "unfollow" : "follow";
        ToolTipService.SetToolTip(follow, isSubscribed ? "unfollow" : "follow");
    }

    public static Button? FindTrackButton(StackPanel host, CatalogTrack track) =>
        host.Children.OfType<StackPanel>().Where(panel => Equals(panel.Tag, TrackGridTag))
            .SelectMany(grid => grid.Children.OfType<StackPanel>())
            .SelectMany(row => row.Children.OfType<Button>())
            .FirstOrDefault(button => ReferenceEquals(button.Tag, track));

    public bool SwapPlaylistTracks(StackPanel host, int fromIndex, int toIndex)
    {
        var grid = host.Children.OfType<StackPanel>().FirstOrDefault(panel => Equals(panel.Tag, TrackGridTag));
        if (grid is null) return false;
        var buttons = grid.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<Button>()).ToList();
        if (fromIndex < 0 || toIndex < 0 || fromIndex >= buttons.Count || toIndex >= buttons.Count || fromIndex == toIndex)
            return false;
        var moved = buttons[fromIndex];
        buttons.RemoveAt(fromIndex);
        buttons.Insert(toIndex, moved);
        const int columns = TrackColumns;
        var rows = grid.Children.OfType<StackPanel>().ToList();
        foreach (var row in rows)
            row.Children.Clear();
        for (var index = 0; index < buttons.Count; index++)
        {
            var rowIndex = index / columns;
            if (rowIndex >= rows.Count) return false;
            rows[rowIndex].Children.Add(buttons[index]);
            HomeShelfRenderer.SetTrackNumber(buttons[index], index + 1);
        }
        return true;
    }

    private static StackPanel CreateCubeGrid(IReadOnlyList<HomeCard> cards, Func<HomeCard, Button> createCard)
    {
        var grid = new StackPanel { Spacing = HomeShelfRenderer.CardSpacing, Margin = new Thickness(0, 0, 8, 0) };
        for (var index = 0; index < cards.Count; index++)
        {
            var button = createCard(cards[index]);
            AddToRows(grid, CubeColumns, HomeShelfRenderer.CardSpacing, button);
            MotionHelper.DropIn(button, 24 + index / CubeColumns * CubeColumns * 12);
        }
        return grid;
    }

    public IEnumerable<string> FirstVisibleImageUrls(CatalogPage page)
    {
        if (!string.IsNullOrWhiteSpace(page.BannerUrl))
            yield return page.BannerUrl;
        if (!string.IsNullOrWhiteSpace(page.AvatarUrl))
            yield return page.AvatarUrl;
        if (!string.IsNullOrWhiteSpace(page.ThumbnailUrl) && !HomeShelfRenderer.IsLikedMusic(page.Href))
            yield return page.ThumbnailUrl;
        foreach (var shelf in page.Shelves.Take(1))
        {
            foreach (var card in shelf.Cards.Take(6))
            {
                if (!string.IsNullOrWhiteSpace(card.ThumbnailUrl))
                    yield return card.ThumbnailUrl;
            }
        }
        foreach (var track in page.Tracks.Take(8))
        {
            if (!string.IsNullOrWhiteSpace(track.ThumbnailUrl))
                yield return track.ThumbnailUrl;
        }
    }

    private UIElement CreateSearchTabs(CatalogPage page, string searchTab, Func<string, Brush> getBrush, RoutedEventHandler? searchTabHandler)
    {
        var titles = new List<string> { PageTab.All };
        foreach (var tab in page.Tabs)
        {
            if (!string.IsNullOrWhiteSpace(tab.Title) && !titles.Contains(tab.Title, StringComparer.OrdinalIgnoreCase))
                titles.Add(tab.Title);
        }
        if (titles.Count == 1)
            titles.AddRange([PageTab.Songs, PageTab.Videos, PageTab.Albums, PageTab.Artists, PageTab.Playlists, "profiles"]);

        var selected = string.IsNullOrWhiteSpace(searchTab) ? PageTab.All : searchTab;
        var selectedFromPage = page.Tabs.FirstOrDefault(tab => tab.Selected)?.Title;
        if (!string.IsNullOrWhiteSpace(selectedFromPage) && string.Equals(selected, PageTab.All, StringComparison.OrdinalIgnoreCase))
            selected = selectedFromPage;

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var tab in titles)
        {
            var button = new Button
            {
                Content = tab.ToLowerInvariant(),
                Tag = tab,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = double.NaN,
                MinWidth = 72,
                Height = 38,
                Padding = new Thickness(14, 0, 14, 0),
                Opacity = string.Equals(selected, tab, StringComparison.OrdinalIgnoreCase) ? 1 : 0.55,
                Foreground = getBrush("LeafTextBrush"),
            };
            if (searchTabHandler is not null)
                pageCleanup.Click(button, searchTabHandler);
            tabs.Children.Add(button);
        }
        return new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 12),
            Children =
            {
                new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    HorizontalScrollMode = ScrollMode.Enabled,
                    VerticalScrollMode = ScrollMode.Disabled,
                    Content = tabs,
                },
            },
        };
    }

    private StackPanel CreateLibraryTabs(string libraryTab, Func<string, Brush> getBrush, RoutedEventHandler libraryTabHandler)
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var tab in new[] { PageTab.Playlists, PageTab.Songs, PageTab.Albums, PageTab.Artists })
        {
            var button = new Button
            {
                Content = tab,
                Tag = tab,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = 96,
                Opacity = string.Equals(libraryTab, tab, StringComparison.OrdinalIgnoreCase) ? 1 : 0.55,
                Foreground = getBrush("LeafTextBrush"),
            };
            pageCleanup.Click(button, libraryTabHandler);
            tabs.Children.Add(button);
        }
        return tabs;
    }

    private StackPanel CreateProfileTabs(string openTab, double middleGap, Func<string, Brush> getBrush, RoutedEventHandler? profileTabHandler)
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = ProfileTabSpacing };
        for (var index = 0; index < ProfileTabs.Length; index++)
        {
            if (index == ProfileTabs.Length / 2) tabs.Children.Add(new Border { Width = middleGap });
            var tab = CreateProfileTab(ProfileTabs[index], profileTabHandler);
            ShowProfileTab(tab, ProfileTabs[index] == openTab, getBrush);
            profileTabs.Add(tab);
            tabs.Children.Add(tab);
        }
        return tabs;
    }

    // 0 leaves the gap in the middle, 1 closes it.
    private static void MoveTabsTogether(StackPanel tabs, double middleGap, double part)
    {
        var distance = (middleGap + ProfileTabSpacing) / 2 * part;
        var middle = tabs.Children.Count / 2;
        for (var index = 0; index < tabs.Children.Count; index++)
            if (tabs.Children[index].RenderTransform is TranslateTransform move) move.X = Math.Sign(middle - index) * distance;
    }

    private Border CreateProfileTab(string tab, RoutedEventHandler? clickHandler)
    {
        const double line = 2;
        const double radius = ProfileTabHeight / 2;
        var button = new Button
        {
            Content = tab,
            Tag = tab,
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = ProfileTabWidth - line * 2,
            Height = ProfileTabHeight - line * 2,
            CornerRadius = new CornerRadius(radius - line),
        };
        if (clickHandler is not null) pageCleanup.Click(button, clickHandler);
        return new Border
        {
            Width = ProfileTabWidth,
            Height = ProfileTabHeight,
            CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(line),
            RenderTransform = new TranslateTransform(),
            Tag = tab,
            Child = button,
        };
    }

    // All of them have the color of the wave as a line. The open one is filled with it.
    private static void ShowProfileTab(Border tab, bool isOpen, Func<string, Brush> getBrush)
    {
        tab.BorderBrush = getBrush("LeafAccentBrush");
        tab.Background = getBrush(isOpen ? "LeafAccentBrush" : "LeafSurfaceBrush");
        var button = (Button)tab.Child;
        button.FontWeight = isOpen ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        button.Foreground = isOpen ? ThemeService.MostReadable(getBrush("LeafAccentBrush"), getBrush("LeafTextBrush"), getBrush("LeafBackgroundBrush")) : getBrush("LeafTextBrush");
        button.IsHitTestVisible = !isOpen;
        // The mouse is still on a tab that was just clicked, and the hover color would cover the fill.
        if (VisualTreeHelper.GetChildrenCount(button) > 0 && VisualTreeHelper.GetChild(button, 0) is Grid { Children: [Border hoverFill, ..] })
            hoverFill.Visibility = isOpen ? Visibility.Collapsed : Visibility.Visible;
    }

    private FrameworkElement CreateProfileHeader(
        CatalogPage page,
        Func<string, Brush> getBrush,
        NativePageActions? actions,
        Thickness pagePadding,
        ImageSource? picture,
        bool animate)
    {
        const double avatarSize = 168;
        const double waveHeight = 18;
        var top = new Grid
        {
            // The banner reaches the window edges, so it steps out of the page padding.
            Margin = new Thickness(-pagePadding.Left, -pagePadding.Top, -pagePadding.Right, 0),
        };
        // The picture, and a shadow in each lower corner that makes the text there readable.
        Microsoft.UI.Xaml.Shapes.Path[] bannerLayers =
        [
            CreateBannerLayer(picture is null ? getBrush("LeafDeepBrush") : new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill }),
            CreateBannerLayer(CreateCornerShadow(0)),
            CreateBannerLayer(CreateCornerShadow(1)),
        ];
        var wave = new Microsoft.UI.Xaml.Shapes.Path
        {
            Stroke = getBrush("LeafAccentBrush"),
            StrokeThickness = 7,
            Height = waveHeight,
            VerticalAlignment = VerticalAlignment.Top,
            Stretch = Stretch.None,
        };
        var avatar = new Border
        {
            Width = avatarSize,
            Height = avatarSize,
            CornerRadius = new CornerRadius(avatarSize / 2),
            Background = getBrush("LeafSurfaceBrush"),
            BorderBrush = getBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(4),
        };
        _ = HomeShelfRenderer.LoadArtIntoBorderAsync(avatar, string.IsNullOrWhiteSpace(page.AvatarUrl) ? page.ThumbnailUrl : page.AvatarUrl);
        var avatarHost = new Grid
        {
            Width = avatarSize,
            Height = avatarSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { avatar },
        };
        if (actions?.SubscribeHandler is not null)
            avatarHost.Children.Add(CreateFollowBadge(page.IsSubscribed, getBrush, actions.SubscribeHandler));
        var about = CreateProfileAbout(page, avatarSize);
        var openTab = actions?.ProfileTab ?? PageTab.All;
        var tabs = CreateProfileTabs(openTab, avatarSize, getBrush, actions?.ProfileTabHandler);
        tabs.VerticalAlignment = VerticalAlignment.Top;

        // A wider window shows a higher banner, so about the same part of the picture is visible.
        void Place()
        {
            var width = Math.Max(top.ActualWidth, 640);
            var waveTop = Math.Round(Math.Clamp(width * 0.28, 270, 460));
            top.Height = waveTop + waveHeight / 2 + avatarSize / 2;
            about.Height = waveTop;
            wave.Margin = new Thickness(0, waveTop, 0, 0);
            tabs.Margin = new Thickness(0, waveTop + (waveHeight - ProfileTabHeight) / 2, 0, 0);
            foreach (var layer in bannerLayers) DrawBanner(layer, width, waveTop);
            DrawHairline(wave, width);
        }
        void OnLoaded(object sender, RoutedEventArgs e) => Place();
        void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.NewSize.Width != e.PreviousSize.Width) Place();
        }
        Place();
        top.Loaded += OnLoaded;
        top.SizeChanged += OnSizeChanged;
        pageCleanup.Add(Unsubscribe);
        void Unsubscribe()
        {
            top.Loaded -= OnLoaded;
            top.SizeChanged -= OnSizeChanged;
        }
        foreach (var layer in bannerLayers) top.Children.Add(layer);
        top.Children.Add(about);
        top.Children.Add(wave);
        top.Children.Add(tabs);
        top.Children.Add(avatarHost);

        var body = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 0, 4) };
        body.Children.Add(top);
        if (actions?.Overlay is { } overlay)
        {
            var floatingTabs = CreateProfileTabs(openTab, avatarSize, getBrush, actions.ProfileTabHandler);
            FontHelper.Apply(floatingTabs, actions.FontFamily);
            // The tabs come together after the avatar between them has left the page.
            const double avatarGone = (avatarSize + ProfileTabHeight) / 2;
            const double joinLength = 150;
            FloatingBar.Attach(overlay, tabs, floatingTabs, avatarGone, avatarGone + joinLength, ShowJoined, pageCleanup);

            void ShowJoined(double part)
            {
                MoveTabsTogether(tabs, avatarSize, part);
                MoveTabsTogether(floatingTabs, avatarSize, part);
            }
        }
        if (animate) MotionHelper.DropIn(body, 20);
        return body;
    }

    // How much room the floating tabs need at the top of the page.
    public const double FloatingTabsHeight = FloatingBar.TopSpace * 2 + ProfileTabHeight;

    private static Microsoft.UI.Xaml.Shapes.Path CreateBannerLayer(Brush fill) => new()
    {
        Fill = fill,
        VerticalAlignment = VerticalAlignment.Top,
        Stretch = Stretch.None,
    };

    // Dark in one lower corner, gone before the middle. The side is 0 for left and 1 for right.
    private static RadialGradientBrush CreateCornerShadow(double side)
    {
        const int steps = 12;
        const double darkest = 225;
        // Above 1 it gets lighter right from the corner and then ends very slowly, so no edge is visible.
        const double softness = 1.8;
        var dark = ((SolidColorBrush)ThemeService.GetBrush("LeafOverlayBrush")).Color;
        var shadow = new RadialGradientBrush
        {
            Center = new Windows.Foundation.Point(side, 1),
            GradientOrigin = new Windows.Foundation.Point(side, 1),
            RadiusX = 0.42,
            RadiusY = 0.6,
        };
        for (var step = 0; step <= steps; step++)
        {
            var distance = (double)step / steps;
            var alpha = (byte)(darkest * Math.Pow(1 - distance, softness));
            shadow.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(alpha, dark.R, dark.G, dark.B), Offset = distance });
        }
        return shadow;
    }

    // A small round button on the edge of the avatar.
    private Border CreateFollowBadge(bool isSubscribed, Func<string, Brush> getBrush, RoutedEventHandler clickHandler)
    {
        const double size = 42;
        const double line = 3;
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = size - line * 2,
            Height = size - line * 2,
            CornerRadius = new CornerRadius(size / 2 - line),
            Content = new leaftube.LeafIcon { IconSize = 20, BrushKey = "LeafButtonBrush" },
        };
        ShowSubscribed(button, isSubscribed);
        pageCleanup.Click(button, clickHandler);
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = getBrush("LeafSurfaceBrush"),
            BorderBrush = getBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(line),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = button,
        };
    }

    // Just above the wave: the name and handle on the left, the numbers on the right, the avatar between them.
    private static Grid CreateProfileAbout(CatalogPage page, double avatarSize)
    {
        var text = ThemeService.GetBrush("LeafOverlayTextBrush");
        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        name.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(page.Title) ? "profile" : page.Title,
            FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = text,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (!string.IsNullOrWhiteSpace(page.Subtitle))
            name.Children.Add(new TextBlock { Text = page.Subtitle, FontSize = 12, Opacity = 0.8, Foreground = text, TextTrimming = TextTrimming.CharacterEllipsis });
        var numbers = new TextBlock
        {
            // A number stays on one line with its label.
            Text = string.Join("  ·  ", page.Stats.Select(stat => stat.Replace(' ', '\u00A0'))),
            FontSize = 12,
            Opacity = 0.8,
            Foreground = text,
            TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        Grid.SetColumn(numbers, 2);
        return new Grid
        {
            VerticalAlignment = VerticalAlignment.Top,
            // The tabs reach a little above the wave.
            Padding = new Thickness(18, 0, 18, 14),
            ColumnSpacing = 14,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(avatarSize) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
            Children = { name, numbers },
        };
    }

    private static void DrawHairline(Microsoft.UI.Xaml.Shapes.Path path, double width)
    {
        var geometry = new PathGeometry();
        var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(0, WaveY(0)), IsClosed = false };
        const int steps = 64;
        for (var index = 1; index <= steps; index++)
        {
            var x = width * index / steps;
            figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(x, WaveY(index)) });
        }
        geometry.Figures.Add(figure);
        path.Data = geometry;
        path.Width = width;
    }

    private static void DrawBanner(Microsoft.UI.Xaml.Shapes.Path path, double width, double waveTop)
    {
        var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(0, 0), IsClosed = true };
        figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(width, 0) });
        const int steps = 64;
        for (var index = steps; index >= 0; index--)
            figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(width * index / steps, waveTop + WaveY(index)) });
        path.Data = new PathGeometry { Figures = { figure } };
        path.Width = width;
    }

    private static double WaveY(int index) => 9 + Math.Sin(index * 0.42) * 3.4;

    // Muted text is too weak on a picture.
    private static Func<string, Brush> ForPicture(Func<string, Brush> getBrush)
    {
        return GetReadable;

        Brush GetReadable(string key) => getBrush(key == "LeafMutedTextBrush" ? "LeafTextBrush" : key);
    }

    private UIElement WithBanner(StackPanel page, string bannerUrl, double opacity, UIElement header) => bannerUrl.Length == 0
        ? header
        : new Grid { Children = { BannerBackdrop.Create(page, bannerUrl, opacity, pageCleanup), header } };

    private UIElement CreateHomeHeader(CatalogPage page, NativePageActions actions, Func<string, Brush> getBrush, Func<HomeCard, Button> createCard, PointerEventHandler pageWheelHandler)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(4, 8, 8, 8) };
        var avatar = new Border
        {
            Width = 72,
            Height = 72,
            CornerRadius = new CornerRadius(36),
            BorderBrush = getBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(2),
            Background = getBrush("LeafSurfaceBrush"),
        };
        _ = HomeShelfRenderer.LoadArtIntoBorderAsync(avatar, page.AvatarUrl);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
        var greetingRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        greetingRow.Children.Add(new TextBlock
        {
            Text = actions.HomeGreeting,
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = getBrush("LeafTextBrush"),
        });
        greetingRow.Children.Add(new leaftube.LeafIcon { Icon = "star-twinkle", IconSize = 16, BrushKey = "LeafButtonBrush", VerticalAlignment = VerticalAlignment.Center });
        text.Children.Add(greetingRow);
        row.Children.Add(avatar);
        row.Children.Add(text);
        var host = new StackPanel { Spacing = 8 };
        host.Children.Add(row);
        if (actions.ShowHomePlaylists && page.HomePlaylists.Count > 0)
        {
            host.Children.Add(new PlaylistFan(page.HomePlaylists.Select(createCard), pageWheelHandler, pageCleanup).Element);
        }
        return host;
    }

    private UIElement CreateDetailHeader(CatalogPage page, Func<string, Brush> getBrush, NativePageActions? actions)
    {
        var art = new Border
        {
            Width = 168,
            Height = 168,
            CornerRadius = new CornerRadius(24),
            Background = getBrush("LeafDeepBrush"),
        };
        var isLikedMusic = HomeShelfRenderer.IsLikedMusic(page.Href);
        if (isLikedMusic)
        {
            art.Background = getBrush("LeafSurfaceBrush");
            art.BorderBrush = getBrush("LeafBorderBrush");
            art.BorderThickness = new Thickness(1);
            art.Child = HomeShelfRenderer.CreateCoverIcon("like");
        }
        var headerArt = !string.IsNullOrWhiteSpace(page.ThumbnailUrl)
            ? page.ThumbnailUrl
            : !string.IsNullOrWhiteSpace(page.BannerUrl)
                ? page.BannerUrl
                : page.Tracks.FirstOrDefault()?.ThumbnailUrl;
        if (!isLikedMusic) _ = HomeShelfRenderer.LoadArtIntoBorderAsync(art, headerArt);
        UIElement artVisual = art;
        if (HomeShelfRenderer.IsStackedPage(page))
        {
            var stack = HomeShelfRenderer.CreatePlaylistStack(168, 24, getBrush, out var backLayer, out var midLayer);
            if (!isLikedMusic)
            {
                _ = HomeShelfRenderer.LoadArtIntoBorderAsync(backLayer, headerArt);
                _ = HomeShelfRenderer.LoadArtIntoBorderAsync(midLayer, headerArt);
            }
            HomeShelfRenderer.AttachStackFront(stack, art);
            pageCleanup.Hover(stack, OnStackEntered, OnStackExited);
            artVisual = stack;
        }

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 6 };
        text.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(page.Title) ? "playlist" : page.Title,
            FontSize = 26,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = getBrush("LeafTextBrush"),
            TextWrapping = TextWrapping.Wrap,
        });
        text.Children.Add(new TextBlock
        {
            Text = page.Subtitle,
            Foreground = getBrush("LeafMutedTextBrush"),
            TextWrapping = TextWrapping.Wrap,
        });

        if (!isLikedMusic && HomeShelfRenderer.IsStackedPage(page))
        {
            // The hover color of the first button starts left of the text, so its icon is in line with it.
            var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(-10, 4, 0, 0) };
            if (!page.IsOwnPlaylist)
                actionsRow.Children.Add(CreateHeaderButton("bookmark", page.IsSaved ? "LeafAccentBrush" : "LeafButtonInactiveBrush", page.IsSaved ? "saved" : "save", actions?.PlaylistSaveHandler));
            actionsRow.Children.Add(CreateHeaderButton("link", "LeafButtonBrush", "share", actions?.PlaylistLinkHandler));
            if (page.IsOwnPlaylist)
                actionsRow.Children.Add(CreateHeaderButton("close", "LeafDangerBrush", "delete playlist", actions?.PlaylistDeleteHandler));
            text.Children.Add(actionsRow);
        }

        var header = new Grid { ColumnSpacing = 18, Margin = new Thickness(0, 4, 12, 18) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(artVisual);
        Grid.SetColumn(text, 1);
        header.Children.Add(text);
        MotionHelper.DropIn(header, 20);
        return header;
    }

    private Button CreateHeaderButton(string icon, string brushKey, string tooltip, RoutedEventHandler? clicked)
    {
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Content = new leaftube.LeafIcon { Icon = icon, IconSize = icon == "close" ? 14 : 18, BrushKey = brushKey },
        };
        ToolTipService.SetToolTip(button, tooltip);
        if (clicked is not null) pageCleanup.Click(button, clicked);
        return button;
    }

    private static void OnStackEntered(object sender, PointerRoutedEventArgs e) => MotionHelper.OpenPlaylistStack((Grid)sender, true);

    private static void OnStackExited(object sender, PointerRoutedEventArgs e) => MotionHelper.OpenPlaylistStack((Grid)sender, false);
}
