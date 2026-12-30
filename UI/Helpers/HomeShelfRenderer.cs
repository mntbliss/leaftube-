using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

internal sealed class HomeShelfRenderer
{
    // Two cards are this far apart to the side. Rows and titles use the same distance.
    private const double CardDistance = 20;
    private const double CardMargin = 6;
    public const double CardArtSize = 156;
    public const int QueueCubeSize = 108;
    public const double CardSpacing = CardDistance - CardMargin * 2;
    // Between cards and a title only the card has a margin.
    public const double TitleSpacing = CardDistance - CardMargin;
    // Space inside a shelf for cards that grow when hovered. It does not move anything.
    private const double HoverRoom = 24;

    // Set while a page with a picture behind it is drawn.
    public bool IsOnPicture { get; set; }

    // Belongs to the page, or the part of it, that is drawn or gets more cards now.
    public EventCleanup Cleanup { get; set; } = new();

    public void Render(
        StackPanel host,
        IReadOnlyList<HomeShelf> shelves,
        Func<string, Brush> getBrush,
        Func<HomeCard, Button> createCard,
        PointerEventHandler shelfWheelHandler,
        Action<UIElement, int> dropIn)
    {
        host.Children.Clear();
        var shelfIndex = 0;
        foreach (var shelf in shelves)
        {
            var section = new StackPanel { Spacing = TitleSpacing, Opacity = 1 };
            var title = NativePageRenderer.CreateShelfTitle(shelf.Title, getBrush);
            title.Margin = new Thickness(CardMargin, 0, 0, 0);
            section.Children.Add(title);

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CardSpacing };
            var cardIndex = 0;
            foreach (var card in shelf.Cards.Take(14))
            {
                var button = createCard(card);
                button.VerticalAlignment = VerticalAlignment.Top;
                row.Children.Add(button);
                dropIn(button, 40 + shelfIndex * 70 + cardIndex * 28);
                cardIndex++;
            }

            section.Children.Add(CreateSidewaysScroller(row, shelfWheelHandler, AlwaysMove, Cleanup).Scroller);
            host.Children.Add(section);
            dropIn(section, shelfIndex * 50);
            shelfIndex++;
        }
    }

    private static bool AlwaysMove() => true;

    // A row of cards that the mouse drags sideways. The wheel scrolls the page, and with shift it moves the row.
    public static SmoothScroll CreateSidewaysScroller(StackPanel row, PointerEventHandler pageWheelHandler, Func<bool> canMove, EventCleanup cleanup, Action? dragEnded = null)
    {
        row.Padding = new Thickness(0, HoverRoom, 8, HoverRoom);
        // Makes the gaps between the cards a part of the row for the mouse.
        row.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled,
            Margin = new Thickness(0, -HoverRoom, 0, -HoverRoom),
            Content = row,
        };
        var scroll = new SmoothScroll(scroller, isSideways: true);
        var drag = new RowDrag(row, scroll, canMove, dragEnded);
        // On the row, because the scroller would move by itself before its own event.
        row.PointerWheelChanged += OnRowWheel;
        // Beside the cards of a short row.
        scroller.PointerWheelChanged += pageWheelHandler;
        cleanup.Add(Release);
        return scroll;

        void Release()
        {
            row.PointerWheelChanged -= OnRowWheel;
            scroller.PointerWheelChanged -= pageWheelHandler;
            drag.Dispose();
            scroll.Dispose();
        }

        void OnRowWheel(object sender, PointerRoutedEventArgs args)
        {
            var wheel = args.GetCurrentPoint(scroller).Properties;
            var isSideways = wheel.IsHorizontalMouseWheel || args.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Shift);
            if (!isSideways || !canMove())
            {
                pageWheelHandler(sender, args);
                return;
            }
            scroll.ScrollBy(wheel.IsHorizontalMouseWheel ? wheel.MouseWheelDelta : -wheel.MouseWheelDelta);
            args.Handled = true;
        }
    }

    public Button CreateCard(
        HomeCard card,
        Func<string, Brush> getBrush,
        RoutedEventHandler clickHandler,
        PointerEventHandler pointerEnteredHandler,
        PointerEventHandler pointerExitedHandler)
    {
        var (titleOverlay, fadeOverlay) = CreateCaption(card.Title);
        MotionHelper.PrepareHoverCaption(titleOverlay, fadeOverlay);

        var mediaKind = ResolveMediaKind(card);
        var isStacked = mediaKind is CardKind.Playlist or CardKind.Album;
        var cover = new Grid { Width = 156, Height = 156 };
        cover.Children.Add(fadeOverlay);
        cover.Children.Add(titleOverlay);
        if (mediaKind is CardKind.Song or CardKind.Video or CardKind.Playlist or CardKind.Album)
        {
            cover.Children.Add(CreateMediaBadge(mediaKind));
        }
        if (mediaKind == CardKind.Shuffle)
            cover.Children.Add(CreateCoverIcon("shuffle"));
        var isLikedMusic = IsLikedMusic(card.Href);
        if (isLikedMusic) cover.Children.Add(CreateCoverIcon("like"));
        var frame = new Border
        {
            Width = 156,
            Height = 156,
            CornerRadius = new CornerRadius(20),
            Background = getBrush("LeafSurfaceBrush"),
            Child = cover,
        };

        UIElement cardVisual = frame;
        var artFrames = new List<Border> { frame };
        var cardWidth = 156d;
        var cardHeight = 156d;
        if (isStacked)
        {
            var stack = CreatePlaylistStack(156, 20, getBrush, out var backLayer, out var midLayer);
            AttachStackFront(stack, frame);
            cardVisual = stack;
            artFrames.Add(midLayer);
            artFrames.Add(backLayer);
            cardWidth = 162;
            cardHeight = 162;
        }
        if (!isLikedMusic) _ = LoadCardArtAsync(artFrames, card);
        if (isStacked)
        {
            frame.BorderBrush = getBrush("LeafBorderBrush");
            frame.BorderThickness = new Thickness(1);
        }

        var author = string.IsNullOrWhiteSpace(card.Subtitle) ? null : new TextBlock
        {
            Text = card.Subtitle,
            FontSize = 11,
            Foreground = getBrush(IsOnPicture ? "LeafTextBrush" : "LeafMutedTextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = cardWidth - 8,
            Tag = card.ChannelHref,
        };

        UIElement content = cardVisual;
        if (author is not null && card.MediaKind is CardKind.Song or CardKind.Video)
        {
            var labeled = new StackPanel { Width = cardWidth, Spacing = 4 };
            labeled.Children.Add(cardVisual);
            labeled.Children.Add(author);
            content = labeled;
            cardHeight += 22;
        }
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafCardButtonStyle"],
            Content = content,
            Tag = new HomeCardVisual(card, titleOverlay, fadeOverlay, author),
            Margin = new Thickness(CardMargin),
            Width = cardWidth,
            Height = cardHeight,
        };
        ToolTipService.SetToolTip(button, new ToolTip
        {
            Content = card.Title,
            Background = ThemeService.GetBrush("LeafOverlayBrush"),
            Foreground = ThemeService.GetBrush("LeafOverlayTextBrush"),
            BorderBrush = ThemeService.GetBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 10, 6),
            CornerRadius = new CornerRadius(8),
        });
        MotionHelper.PrepareHover(button);
        Cleanup.Click(button, clickHandler);
        Cleanup.Hover(button, pointerEnteredHandler, pointerExitedHandler);
        return button;
    }

    public Button CreatePlaylistTrackCard(
        CatalogTrack track,
        int index,
        Func<string, Brush> getBrush,
        RoutedEventHandler clickHandler)
    {
        const double artSize = 156;
        var (titleOverlay, fadeOverlay) = CreateCaption(track.Title);
        MotionHelper.PrepareHoverCaption(titleOverlay, fadeOverlay);
        var cover = new Grid { Width = artSize, Height = artSize };
        cover.Children.Add(fadeOverlay);
        cover.Children.Add(titleOverlay);
        var numberHost = CreateOutlinedNumber(index + 1);
        numberHost.Tag = "track-number";
        cover.Children.Add(numberHost);

        var art = new Border
        {
            Width = artSize,
            Height = artSize,
            CornerRadius = new CornerRadius(20),
            Background = getBrush("LeafSurfaceBrush"),
            Child = cover,
        };
        _ = LoadArtIntoBorderAsync(art, track.ThumbnailUrl, track.Href);

        var title = new TextBlock
        {
            Text = track.Title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = getBrush("LeafTextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = artSize,
        };
        var author = new TextBlock
        {
            Text = track.Subtitle,
            FontSize = 11,
            Foreground = getBrush("LeafMutedTextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = artSize,
        };
        var stack = new StackPanel { Width = artSize, Spacing = 4 };
        stack.Children.Add(art);
        stack.Children.Add(title);
        stack.Children.Add(author);

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafCardButtonStyle"],
            Content = stack,
            Tag = track,
            Width = artSize + 8,
            Margin = new Thickness(CardMargin),
            CanDrag = false,
            AllowDrop = false,
        };
        ToolTipService.SetToolTip(button, track.Title);
        MotionHelper.PrepareHover(button);
        Cleanup.Click(button, clickHandler);
        Cleanup.Hover(button, OnEntered, OnExited);
        return button;

        void OnEntered(object sender, PointerRoutedEventArgs e)
        {
            MotionHelper.SlideHoverCaption(titleOverlay, fadeOverlay, true);
            MotionHelper.HoverLift(button, true);
        }

        void OnExited(object sender, PointerRoutedEventArgs e)
        {
            MotionHelper.SlideHoverCaption(titleOverlay, fadeOverlay, false);
            MotionHelper.HoverLift(button, false);
        }
    }

    private static Grid CreateOutlinedNumber(int number)
    {
        var host = CreateOutlinedText("#" + number, 16, Microsoft.UI.Text.FontWeights.Bold);
        host.HorizontalAlignment = HorizontalAlignment.Left;
        host.VerticalAlignment = VerticalAlignment.Top;
        host.Margin = new Thickness(8, 6, 0, 0);
        return host;
    }

    // White text with a black line around it, readable on any picture.
    public static Grid CreateOutlinedText(string text, double size, Windows.UI.Text.FontWeight weight)
    {
        var host = new Grid();
        foreach (var offset in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1), (0, -1), (0, 1), (-1, 0), (1, 0) })
        {
            host.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0)),
                Margin = new Thickness(offset.Item1, offset.Item2, -offset.Item1, -offset.Item2),
            });
        }
        host.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
        });
        return host;
    }

    public static Grid CreatePlaylistStack(double size, double cornerRadius, Func<string, Brush> getBrush, out Border backLayer, out Border midLayer)
    {
        const double midOffset = 3;
        const double backOffset = 6;
        var stack = new Grid { Width = size + backOffset, Height = size + backOffset };
        backLayer = CreatePlaylistLayer(size, cornerRadius, 0.5, backOffset, getBrush);
        midLayer = CreatePlaylistLayer(size, cornerRadius, 0.76, midOffset, getBrush);
        MotionHelper.PrepareHover(backLayer);
        MotionHelper.PrepareHover(midLayer);
        stack.Children.Add(backLayer);
        stack.Children.Add(midLayer);
        return stack;
    }

    public static void AttachStackFront(Grid stack, FrameworkElement front)
    {
        front.HorizontalAlignment = HorizontalAlignment.Left;
        front.VerticalAlignment = VerticalAlignment.Top;
        front.Margin = new Thickness(0);
        MotionHelper.PrepareHover(front);
        stack.Children.Add(front);
    }

    public static void SetTrackNumber(Button button, int number)
    {
        var host = FindTrackNumberHost(button);
        if (host is null) return;
        var label = "#" + number;
        foreach (var child in host.Children.OfType<TextBlock>())
            child.Text = label;
    }

    private static Grid? FindTrackNumberHost(DependencyObject root)
    {
        if (root is Grid grid && Equals(grid.Tag, "track-number")) return grid;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var found = FindTrackNumberHost(VisualTreeHelper.GetChild(root, index));
            if (found is not null) return found;
        }
        return null;
    }

    public static Button CreateQueueCube(
        CatalogTrack track,
        Func<string, Brush> getBrush,
        RoutedEventHandler clickHandler,
        EventCleanup cleanup)
    {
        var (titleOverlay, fadeOverlay) = CreateCaption(track.Title, fontSize: 11, margin: 8, fadeHeight: 46, cornerRadius: 16);
        var cover = new Grid { Width = QueueCubeSize, Height = QueueCubeSize };
        cover.Children.Add(fadeOverlay);
        cover.Children.Add(titleOverlay);
        // Lies on top of the cover, so it takes no space from it. See QueueCubeOutline.
        cover.Children.Add(new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), IsHitTestVisible = false });
        var frame = new Border
        {
            Width = QueueCubeSize,
            Height = QueueCubeSize,
            CornerRadius = new CornerRadius(16),
            Background = getBrush("LeafSurfaceBrush"),
            Child = cover,
        };
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafCardButtonStyle"],
            Content = frame,
            Tag = track,
            Margin = new Thickness(4),
            Width = QueueCubeSize,
            Height = QueueCubeSize,
        };
        ToolTipService.SetToolTip(button, track.Title);
        cleanup.Click(button, clickHandler);
        MotionHelper.LiftOnHover(button, cleanup);
        return button;
    }

    // The border around the playing song and the one after it. Without a brush it is not visible.
    public static Border? QueueCubeOutline(Button cube) => cube.Content is Border { Child: Grid cover } ? cover.Children.LastOrDefault() as Border : null;

    public static void RenameQueueCube(Button cube, string title)
    {
        if (cube.Content is Border { Child: Grid cover } && cover.Children.OfType<TextBlock>().FirstOrDefault() is { } caption) caption.Text = title;
        ToolTipService.SetToolTip(cube, title);
    }

    public static string ResolveMediaKind(HomeCard card)
    {
        if (!string.IsNullOrWhiteSpace(card.MediaKind))
            return card.MediaKind;
        var href = card.Href ?? "";
        if (href.Contains("playlist", StringComparison.OrdinalIgnoreCase) || href.Contains("/browse/VL", StringComparison.OrdinalIgnoreCase))
            return CardKind.Playlist;
        if (href.Contains("/browse/MPRE", StringComparison.OrdinalIgnoreCase))
            return CardKind.Album;
        if (href.Contains("watch?v=", StringComparison.OrdinalIgnoreCase))
            return CardKind.Song;
        return "";
    }

    // YouTube's own cover of the liked music is purple in every theme, so it is drawn in the theme's colors instead.
    public static bool IsLikedMusic(string? href) => YoutubeUrlHelper.ReadPlaylistId(href) == PlaylistService.LikedMusicId;

    public static leaftube.LeafIcon CreateCoverIcon(string icon) => new()
    {
        Icon = icon,
        IconSize = 60,
        BrushKey = "LeafButtonBrush",
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static bool IsPlaylistPage(CatalogPage page) => IsStackedPage(page) && !IsAlbumPage(page);

    public static bool IsAlbumPage(CatalogPage page)
    {
        return YoutubeUrlHelper.IsAlbumUrl(page.Href)
            || string.Equals(page.Kind, PageKind.Album, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsStackedPage(CatalogPage page)
    {
        var href = page.Href ?? "";
        return href.Contains("playlist", StringComparison.OrdinalIgnoreCase)
            || href.Contains("/browse/VL", StringComparison.OrdinalIgnoreCase)
            || IsAlbumPage(page);
    }

    // The title at the bottom of a cover, and the dark fade behind it.
    private static (TextBlock Title, Border Fade) CreateCaption(string title, double fontSize = 12, double margin = 10, double fadeHeight = 64, double cornerRadius = 20) =>
    (
        new TextBlock
        {
            Text = title,
            Foreground = ThemeService.GetBrush("LeafOverlayTextBrush"),
            FontSize = fontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(margin, 0, margin, margin),
            VerticalAlignment = VerticalAlignment.Bottom,
        },
        new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Height = fadeHeight,
            CornerRadius = new CornerRadius(0, 0, cornerRadius, cornerRadius),
            Background = ThemeService.OverlayFade,
        }
    );

    private static Border CreateMediaBadge(string mediaKind)
    {
        var glyph = mediaKind switch
        {
            CardKind.Video => "\uE714",
            CardKind.Playlist => "\uE81E",
            CardKind.Album => "\uE93C",
            _ => "\uE8D6",
        };
        return new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = ThemeService.OverlayBadge,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 0),
            Child = new FontIcon
            {
                Glyph = glyph,
                FontSize = 12,
                Foreground = ThemeService.GetBrush("LeafOverlayTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    private static Border CreatePlaylistLayer(double size, double cornerRadius, double opacity, double offset, Func<string, Brush> getBrush)
    {
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(cornerRadius),
            Background = getBrush("LeafDeepBrush"),
            Opacity = opacity,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(offset, offset, 0, 0),
        };
    }

    private static async Task LoadCardArtAsync(IReadOnlyList<Border> frames, HomeCard card)
    {
        if (frames.Count == 0) return;
        await LoadArtIntoBorderAsync(frames[0], card.ThumbnailUrl, card.Href);
        if (frames.Count == 1 || frames[0].Background is not ImageBrush art) return;
        foreach (var frame in frames.Skip(1))
            frame.Background = art;
    }

    public static async Task<bool> LoadArtIntoBorderAsync(Border frame, string? thumbnailUrl, string? href = null)
    {
        var loaded = false;
        var size = ImageCache.SizeFor(Math.Max(frame.Width, frame.Height));
        var lowUrl = ImageFallbackHelper.LowResUrl(thumbnailUrl, href);
        if (!string.IsNullOrWhiteSpace(lowUrl))
        {
            var lowBitmap = await ImageCache.GetExactAsync(lowUrl, frame.DispatcherQueue, size)
                ?? await ImageCache.GetAsync(lowUrl, frame.DispatcherQueue, size);
            if (lowBitmap is not null)
            {
                SetArt(frame, lowBitmap);
                loaded = true;
            }
        }

        if (!loaded)
        {
            foreach (var candidate in ImageFallbackHelper.BuildFallbacks(thumbnailUrl, href))
            {
                var bitmap = await ImageCache.GetExactAsync(candidate, frame.DispatcherQueue, size);
                if (bitmap is null) continue;
                SetArt(frame, bitmap);
                loaded = true;
                break;
            }
        }

        // The small image is already as big as a card. On screens with a larger scale it is not.
        if (loaded && size != ImageCache.FullSize && size * ImageCache.ScreenScale <= ImageFallbackHelper.LowResHeight) return true;

        foreach (var highUrl in ImageFallbackHelper.HighResUrls(thumbnailUrl, href))
        {
            var highBitmap = await ImageCache.GetExactAsync(highUrl, frame.DispatcherQueue, size);
            if (highBitmap is null) continue;
            SetArt(frame, highBitmap);
            return true;
        }

        if (!loaded)
        {
            await Task.Delay(280);
            foreach (var candidate in ImageFallbackHelper.BuildFallbacks(thumbnailUrl, href))
            {
                var bitmap = await ImageCache.GetAsync(candidate, frame.DispatcherQueue, size);
                if (bitmap is null) continue;
                SetArt(frame, bitmap);
                return true;
            }
        }
        return loaded;
    }

    private static void SetArt(Border frame, Microsoft.UI.Xaml.Media.Imaging.BitmapSource bitmap)
    {
        // A new brush makes the cover flash, even with the same picture.
        if (frame.Background is ImageBrush shown && ReferenceEquals(shown.ImageSource, bitmap)) return;
        frame.Background = new ImageBrush
        {
            ImageSource = bitmap,
            Stretch = Stretch.UniformToFill,
        };
    }

    internal sealed record HomeCardVisual(HomeCard Card, TextBlock TitleOverlay, Border FadeOverlay, TextBlock? Author);
}
