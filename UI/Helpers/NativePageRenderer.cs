using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using leaftube.Models;

namespace leaftube.UI.Helpers;

internal sealed class NativePageActions
{
    public RoutedEventHandler? PlaylistSaveHandler { get; init; }
    public RoutedEventHandler? PlaylistLikeHandler { get; init; }
    public RoutedEventHandler? SubscribeHandler { get; init; }
    public RoutedEventHandler? ProfileTabHandler { get; init; }
    public Action<Button, CatalogTrack>? PlaylistDragBinder { get; init; }
    public string ProfileTab { get; init; } = "videos";
    public string? HomeGreeting { get; init; }
    public bool ShowHomePlaylists { get; init; }
}

internal sealed class NativePageRenderer
{
    private readonly HomeShelfRenderer shelfRenderer = new();

    public HomeShelfRenderer ShelfRenderer => shelfRenderer;

    public void RenderSkeleton(StackPanel host, Func<string, Brush> getBrush)
    {
        host.Children.Clear();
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

    public void RenderRetry(StackPanel host, Func<string, Brush> getBrush, RoutedEventHandler retryHandler)
    {
        host.Children.Clear();
        var panel = new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 80, 0, 0),
        };
        panel.Children.Add(new TextBlock
        {
            Text = "this page did not arrive",
            Foreground = getBrush("LeafMutedTextBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var retry = new Button
        {
            Content = "retry",
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = 88,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        retry.Click += retryHandler;
        panel.Children.Add(retry);
        host.Children.Add(panel);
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
        string searchTab = "all",
        RoutedEventHandler? searchTabHandler = null,
        NativePageActions? actions = null,
        bool animate = true)
    {
        host.Children.Clear();
        if (page.Kind == "home" && actions?.HomeGreeting is not null)
            host.Children.Add(CreateHomeHeader(page, actions, getBrush, createCard));
        if (page.Kind == "library")
            host.Children.Add(CreateLibraryTabs(libraryTab, getBrush, libraryTabHandler));
        if (page.Kind == "search")
            host.Children.Add(CreateSearchTabs(page, searchTab, getBrush, searchTabHandler));

        if (page.Kind == "profile" || YoutubeUrlHelper.SectionForUrl(page.Href ?? "") == "profile")
        {
            host.Children.Add(CreateProfileHeader(page, getBrush, actions, host.Padding));
            host.Children.Add(CreateProfileTabs(actions?.ProfileTab ?? "videos", getBrush, actions?.ProfileTabHandler));
            RenderProfileBody(host, page, getBrush, createCard, trackClickHandler, shelfWheelHandler, actions?.ProfileTab ?? "videos");
            return;
        }

        if (page.Kind is "detail" or "player")
            host.Children.Add(CreateDetailHeader(page, getBrush, actions));

        if (page.Kind == "search")
        {
            foreach (var shelf in page.Shelves)
            {
                host.Children.Add(new TextBlock
                {
                    Text = shelf.Title,
                    FontSize = 15,
                    Foreground = getBrush("LeafMutedTextBrush"),
                });
                host.Children.Add(CreateCubeGrid(shelf.Cards, createCard));
            }
            if (page.Shelves.Count == 0 && page.Tracks.Count > 0)
                host.Children.Add(CreateCubeGrid(page.Tracks.Select(track => new HomeCard
                {
                    Title = track.Title,
                    Subtitle = track.Subtitle,
                    ThumbnailUrl = track.ThumbnailUrl,
                    Href = track.Href,
                    MediaKind = HomeShelfRenderer.ResolveMediaKind(new HomeCard { Href = track.Href }),
                }).ToList(), createCard));
            return;
        }

        if ((HomeShelfRenderer.IsPlaylistPage(page) || HomeShelfRenderer.IsAlbumPage(page)) && page.Tracks.Count > 0)
        {
            host.Children.Add(CreatePlaylistTrackGrid(page.Tracks, getBrush, trackClickHandler, actions?.PlaylistDragBinder, animate));
        }
        else if (page.Tracks.Count > 0)
        {
            var cards = page.Tracks.Select(track => new HomeCard
            {
                Title = track.Title,
                Subtitle = track.Subtitle,
                ThumbnailUrl = track.ThumbnailUrl,
                Href = track.Href,
                MediaKind = HomeShelfRenderer.ResolveMediaKind(new HomeCard { Href = track.Href }),
            }).ToList();
            host.Children.Add(CreateCubeGrid(cards, createCard));
        }

        if (page.Shelves.Count > 0 && (page.Kind is not "detail" || page.Tracks.Count == 0))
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

    private void RenderProfileBody(
        StackPanel host,
        CatalogPage page,
        Func<string, Brush> getBrush,
        Func<HomeCard, Button> createCard,
        RoutedEventHandler trackClickHandler,
        PointerEventHandler shelfWheelHandler,
        string profileTab)
    {
        var showPlaylists = string.Equals(profileTab, "playlists", StringComparison.OrdinalIgnoreCase);
        if (showPlaylists)
        {
            var playlistShelves = page.Shelves.Where(IsPlaylistShelf).ToList();
            var playlistCards = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                string.Equals(card.MediaKind, "playlist", StringComparison.OrdinalIgnoreCase)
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

        if (page.Tracks.Count > 0)
        {
            host.Children.Add(CreateCubeGrid(page.Tracks.Select(track => new HomeCard
            {
                Title = track.Title,
                Subtitle = track.Subtitle,
                ThumbnailUrl = track.ThumbnailUrl,
                Href = track.Href,
                MediaKind = HomeShelfRenderer.ResolveMediaKind(new HomeCard { Href = track.Href }),
            }).ToList(), createCard));
        }

        var videoShelves = page.Shelves.Where(shelf => !IsPlaylistShelf(shelf)).ToList();
        if (videoShelves.Count > 0)
        {
            foreach (var shelf in videoShelves)
            {
                host.Children.Add(new TextBlock
                {
                    Text = shelf.Title,
                    FontSize = 15,
                    Foreground = getBrush("LeafMutedTextBrush"),
                });
                host.Children.Add(CreateCubeGrid(shelf.Cards, createCard));
            }
        }
        else if (page.Tracks.Count == 0)
        {
            var leftover = page.Shelves.SelectMany(shelf => shelf.Cards).Where(card =>
                !string.Equals(card.MediaKind, "playlist", StringComparison.OrdinalIgnoreCase)).ToList();
            if (leftover.Count > 0)
                host.Children.Add(CreateCubeGrid(leftover, createCard));
        }
    }

    private static bool IsPlaylistShelf(HomeShelf shelf)
    {
        if ((shelf.Title ?? "").Contains("playlist", StringComparison.OrdinalIgnoreCase)) return true;
        return shelf.Cards.Count > 0 && shelf.Cards.All(card =>
            string.Equals(card.MediaKind, "playlist", StringComparison.OrdinalIgnoreCase)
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
        const int columns = 5;
        for (var index = 0; index < tracks.Count; index += columns)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var pair in tracks.Skip(index).Take(columns).Select((track, offset) => (track, index: index + offset)))
            {
                var button = shelfRenderer.CreatePlaylistTrackCard(pair.track, pair.index, getBrush, trackClickHandler);
                dragBinder?.Invoke(button, pair.track);
                row.Children.Add(button);
                if (animate)
                    MotionHelper.DropIn(button, 24 + index * 12);
            }
            grid.Children.Add(row);
        }
        grid.Tag = "playlist-track-grid";
        return grid;
    }

    public bool SwapPlaylistTracks(StackPanel host, int fromIndex, int toIndex)
    {
        var grid = host.Children.OfType<StackPanel>().FirstOrDefault(panel => Equals(panel.Tag, "playlist-track-grid"));
        if (grid is null) return false;
        var buttons = grid.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<Button>()).ToList();
        if (fromIndex < 0 || toIndex < 0 || fromIndex >= buttons.Count || toIndex >= buttons.Count || fromIndex == toIndex)
            return false;
        var moved = buttons[fromIndex];
        buttons.RemoveAt(fromIndex);
        buttons.Insert(toIndex, moved);
        const int columns = 5;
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
        const int columns = 6;
        for (var index = 0; index < cards.Count; index += columns)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = HomeShelfRenderer.CardSpacing };
            foreach (var card in cards.Skip(index).Take(columns))
            {
                var button = createCard(card);
                row.Children.Add(button);
                MotionHelper.DropIn(button, 24 + index * 12);
            }
            grid.Children.Add(row);
        }
        return grid;
    }

    public IEnumerable<string> FirstVisibleImageUrls(CatalogPage page)
    {
        if (!string.IsNullOrWhiteSpace(page.BannerUrl))
            yield return page.BannerUrl;
        if (!string.IsNullOrWhiteSpace(page.AvatarUrl))
            yield return page.AvatarUrl;
        if (!string.IsNullOrWhiteSpace(page.ThumbnailUrl))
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

    public IEnumerable<string> PrefetchImageUrls(CatalogPage page)
    {
        if (!string.IsNullOrWhiteSpace(page.BannerUrl))
            yield return page.BannerUrl;
        if (!string.IsNullOrWhiteSpace(page.AvatarUrl))
            yield return page.AvatarUrl;
        foreach (var shelf in page.Shelves)
        {
            foreach (var card in shelf.Cards.Take(36))
            {
                if (!string.IsNullOrWhiteSpace(card.ThumbnailUrl))
                    yield return card.ThumbnailUrl;
            }
        }
        foreach (var track in page.Tracks.Take(24))
        {
            if (!string.IsNullOrWhiteSpace(track.ThumbnailUrl))
                yield return track.ThumbnailUrl;
        }
    }

    private static UIElement CreateSearchTabs(CatalogPage page, string searchTab, Func<string, Brush> getBrush, RoutedEventHandler? searchTabHandler)
    {
        var titles = new List<string> { "all" };
        foreach (var tab in page.Tabs)
        {
            if (!string.IsNullOrWhiteSpace(tab.Title) && !titles.Contains(tab.Title, StringComparer.OrdinalIgnoreCase))
                titles.Add(tab.Title);
        }
        if (titles.Count == 1)
            titles.AddRange(["songs", "videos", "albums", "artists", "playlists", "profiles"]);

        var selected = string.IsNullOrWhiteSpace(searchTab) ? "all" : searchTab;
        var selectedFromPage = page.Tabs.FirstOrDefault(tab => tab.Selected)?.Title;
        if (!string.IsNullOrWhiteSpace(selectedFromPage) && string.Equals(selected, "all", StringComparison.OrdinalIgnoreCase))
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
                button.Click += searchTabHandler;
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

    private static StackPanel CreateLibraryTabs(string libraryTab, Func<string, Brush> getBrush, RoutedEventHandler libraryTabHandler)
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var tab in new[] { "playlists", "songs", "albums", "artists" })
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
            button.Click += libraryTabHandler;
            tabs.Children.Add(button);
        }
        return tabs;
    }

    private static StackPanel CreateProfileTabs(string profileTab, Func<string, Brush> getBrush, RoutedEventHandler? profileTabHandler)
    {
        var tabs = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 16),
        };
        foreach (var tab in new[] { "videos", "playlists" })
        {
            var button = new Button
            {
                Content = tab,
                Tag = tab,
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = 108,
                Opacity = string.Equals(profileTab, tab, StringComparison.OrdinalIgnoreCase) ? 1 : 0.55,
                Foreground = getBrush("LeafTextBrush"),
            };
            if (profileTabHandler is not null)
                button.Click += profileTabHandler;
            tabs.Children.Add(button);
        }
        return tabs;
    }

    private UIElement CreateProfileHeader(CatalogPage page, Func<string, Brush> getBrush, NativePageActions? actions, Thickness pagePadding)
    {
        const double bannerHeight = 214;
        const double avatarSize = 118;
        // High enough that even the lowest point of the wave covers the flat end of the image.
        const double waveTop = bannerHeight - 17;
        var host = new Grid
        {
            Height = bannerHeight + avatarSize / 2 + 10,
            // The banner reaches the window edges, so it steps out of the page padding.
            Margin = new Thickness(-pagePadding.Left, -pagePadding.Top, -pagePadding.Right, 8),
        };

        var banner = new Border
        {
            Height = bannerHeight,
            VerticalAlignment = VerticalAlignment.Top,
            Background = getBrush("LeafDeepBrush"),
            CornerRadius = new CornerRadius(0),
        };
        _ = HomeShelfRenderer.LoadArtIntoBorderAsync(banner, string.IsNullOrWhiteSpace(page.BannerUrl) ? page.ThumbnailUrl : page.BannerUrl);
        host.Children.Add(banner);

        var waveMask = new Microsoft.UI.Xaml.Shapes.Path
        {
            Fill = getBrush("LeafBackgroundBrush"),
            VerticalAlignment = VerticalAlignment.Top,
            Stretch = Stretch.None,
        };
        var wave = new Microsoft.UI.Xaml.Shapes.Path
        {
            Stroke = getBrush("LeafAccentBrush"),
            StrokeThickness = 7,
            Height = 18,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, waveTop, 0, 0),
            Stretch = Stretch.None,
        };
        void DrawProfileWave()
        {
            var width = Math.Max(host.ActualWidth, 640);
            DrawWaveMask(waveMask, width, waveTop, bannerHeight + 2);
            DrawHairline(wave, width);
        }
        host.Loaded += (_, _) => DrawProfileWave();
        host.SizeChanged += (_, _) => DrawProfileWave();
        host.Children.Add(waveMask);
        host.Children.Add(wave);

        var avatar = new Border
        {
            Width = avatarSize,
            Height = avatarSize,
            CornerRadius = new CornerRadius(avatarSize / 2),
            Background = getBrush("LeafSurfaceBrush"),
            BorderBrush = getBrush("LeafBackgroundBrush"),
            BorderThickness = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, bannerHeight - avatarSize / 2 + 6, 0, 0),
        };
        _ = HomeShelfRenderer.LoadArtIntoBorderAsync(avatar, string.IsNullOrWhiteSpace(page.AvatarUrl) ? page.ThumbnailUrl : page.AvatarUrl);
        host.Children.Add(avatar);

        var body = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 4) };
        body.Children.Add(host);
        body.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(page.Title) ? "profile" : page.Title,
            FontSize = 26,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = getBrush("LeafTextBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(page.Subtitle))
        {
            body.Children.Add(new TextBlock
            {
                Text = page.Subtitle,
                Foreground = getBrush("LeafMutedTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
            });
        }

        var subscribe = new Button
        {
            Content = page.IsSubscribed ? "subscribed" : "subscribe",
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            Width = 128,
            Height = 38,
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = getBrush("LeafTextBrush"),
            Background = getBrush("LeafSurfaceBrush"),
        };
        if (actions?.SubscribeHandler is not null)
            subscribe.Click += actions.SubscribeHandler;
        body.Children.Add(subscribe);
        MotionHelper.DropIn(body, 20);
        return body;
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

    private static void DrawWaveMask(Microsoft.UI.Xaml.Shapes.Path path, double width, double waveTop, double bottom)
    {
        var geometry = new PathGeometry();
        var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(0, waveTop + WaveY(0)), IsClosed = true };
        const int steps = 64;
        for (var index = 1; index <= steps; index++)
        {
            var x = width * index / steps;
            figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(x, waveTop + WaveY(index)) });
        }
        figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(width, bottom) });
        figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(0, bottom) });
        geometry.Figures.Add(figure);
        path.Data = geometry;
        path.Width = width;
        path.Height = bottom;
    }

    private static double WaveY(int index) => 9 + Math.Sin(index * 0.42) * 3.4;

    private UIElement CreateHomeHeader(CatalogPage page, NativePageActions actions, Func<string, Brush> getBrush, Func<HomeCard, Button> createCard)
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
        text.Children.Add(new TextBlock
        {
            Text = actions.HomeGreeting,
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = getBrush("LeafTextBrush"),
        });
        var accent = new leaftube.LeafIcon { Icon = "star-twinkle", IconSize = 16, VerticalAlignment = VerticalAlignment.Center };
        var greetingRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        greetingRow.Children.Add(text.Children[0]);
        text.Children.RemoveAt(0);
        greetingRow.Children.Add(accent);
        text.Children.Insert(0, greetingRow);
        row.Children.Add(avatar);
        row.Children.Add(text);
        var host = new StackPanel { Spacing = 8 };
        host.Children.Add(row);
        if (actions.ShowHomePlaylists && page.HomePlaylists.Count > 0)
        {
            var playlists = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                MaxHeight = 128,
                Opacity = 0.35,
            };
            foreach (var playlist in page.HomePlaylists.Take(8))
            {
                var button = createCard(playlist);
                playlists.Children.Add(button);
            }
            var playlistHost = new Border { Child = playlists, MaxHeight = 128 };
            playlistHost.PointerEntered += (_, _) =>
            {
                playlists.Opacity = 1;
                playlists.MaxHeight = 228;
                playlistHost.MaxHeight = 228;
            };
            playlistHost.PointerExited += (_, _) =>
            {
                playlists.Opacity = 0.35;
                playlists.MaxHeight = 128;
                playlistHost.MaxHeight = 128;
            };
            host.Children.Add(playlistHost);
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
        var headerArt = !string.IsNullOrWhiteSpace(page.ThumbnailUrl)
            ? page.ThumbnailUrl
            : !string.IsNullOrWhiteSpace(page.BannerUrl)
                ? page.BannerUrl
                : page.Tracks.FirstOrDefault()?.ThumbnailUrl;
        _ = HomeShelfRenderer.LoadArtIntoBorderAsync(art, headerArt);
        UIElement artVisual = art;
        if (HomeShelfRenderer.IsStackedPage(page))
        {
            var stack = HomeShelfRenderer.CreatePlaylistStack(168, 24, getBrush, out var backLayer, out var midLayer);
            _ = HomeShelfRenderer.LoadArtIntoBorderAsync(backLayer, headerArt);
            _ = HomeShelfRenderer.LoadArtIntoBorderAsync(midLayer, headerArt);
            HomeShelfRenderer.AttachStackFront(stack, art);
            stack.PointerEntered += (_, _) => MotionHelper.OpenPlaylistStack(stack, true);
            stack.PointerExited += (_, _) => MotionHelper.OpenPlaylistStack(stack, false);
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

        if (HomeShelfRenderer.IsStackedPage(page))
        {
            var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
            var save = new Button
            {
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = 38,
                Height = 38,
                Content = new leaftube.LeafIcon
                {
                    Icon = "bookmark",
                    IconSize = 18,
                    BrushKey = page.IsSaved ? "LeafAccentBrush" : "LeafButtonInactiveBrush",
                },
            };
            var like = new Button
            {
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                Width = 38,
                Height = 38,
                Content = new leaftube.LeafIcon
                {
                    Icon = "like",
                    IconSize = 18,
                    BrushKey = page.IsLiked ? "LeafAccentBrush" : "LeafButtonInactiveBrush",
                },
            };
            ToolTipService.SetToolTip(save, page.IsSaved ? "saved" : "save");
            ToolTipService.SetToolTip(like, page.IsLiked ? "liked" : "like");
            if (actions?.PlaylistSaveHandler is not null)
                save.Click += actions.PlaylistSaveHandler;
            if (actions?.PlaylistLikeHandler is not null)
                like.Click += actions.PlaylistLikeHandler;
            actionsRow.Children.Add(save);
            actionsRow.Children.Add(like);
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
}
