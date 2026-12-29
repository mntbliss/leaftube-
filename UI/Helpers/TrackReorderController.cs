using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

internal sealed class TrackReorderController : IDisposable
{
    private readonly List<UIElement> hosts = [];
    private readonly PointerEventHandler pressedHandler;
    private readonly PointerEventHandler movedHandler;
    private readonly PointerEventHandler releasedHandler;
    private CatalogTrack? track;
    private Button? button;
    private Windows.Foundation.Point start;
    private bool dragging;
    private UIElement? host;
    private Border? preview;

    public TrackReorderController()
    {
        pressedHandler = OnPressed;
        movedHandler = OnMoved;
        releasedHandler = OnReleased;
    }

    public bool IgnoreNextClick { get; private set; }
    public Canvas? PreviewHost { get; set; }
    public Func<string, Brush>? GetBrush { get; set; }

    public void Attach(UIElement reorderHost)
    {
        hosts.Add(reorderHost);
        reorderHost.AddHandler(UIElement.PointerPressedEvent, pressedHandler, true);
        reorderHost.AddHandler(UIElement.PointerMovedEvent, movedHandler, true);
        reorderHost.AddHandler(UIElement.PointerReleasedEvent, releasedHandler, true);
        reorderHost.AddHandler(UIElement.PointerCaptureLostEvent, releasedHandler, true);
    }

    public void Dispose()
    {
        foreach (var reorderHost in hosts)
        {
            reorderHost.RemoveHandler(UIElement.PointerPressedEvent, pressedHandler);
            reorderHost.RemoveHandler(UIElement.PointerMovedEvent, movedHandler);
            reorderHost.RemoveHandler(UIElement.PointerReleasedEvent, releasedHandler);
            reorderHost.RemoveHandler(UIElement.PointerCaptureLostEvent, releasedHandler);
        }
        hosts.Clear();
    }

    public bool ConsumeIgnoredClick()
    {
        if (!IgnoreNextClick) return false;
        IgnoreNextClick = false;
        return true;
    }

    public event Func<CatalogTrack, CatalogTrack, bool, Task>? ReorderRequested;
    public Func<bool>? IsPlayerPageVisible { get; set; }
    public Action<bool>? SetScrollEnabled { get; set; }
    public Func<UIElement?>? FindRoot { get; set; }

    private void OnPressed(object sender, PointerRoutedEventArgs args)
    {
        IgnoreNextClick = false;
        // The right button opens a menu instead.
        if (args.GetCurrentPoint(null).Properties.IsRightButtonPressed) return;
        host = sender as UIElement;
        button = FindTrackButtonAt(args.GetCurrentPoint(null).Position, null);
        track = button?.Tag as CatalogTrack;
        start = args.GetCurrentPoint(null).Position;
        dragging = false;
        HidePreview();
    }

    private void OnMoved(object sender, PointerRoutedEventArgs args)
    {
        if (track is null || button is null) return;
        var point = args.GetCurrentPoint(null).Position;
        if (!dragging && Math.Abs(point.X - start.X) + Math.Abs(point.Y - start.Y) < 8) return;
        if (!dragging)
        {
            dragging = true;
            host?.CapturePointer(args.Pointer);
            button.Opacity = 0.38;
            SetScrollEnabled?.Invoke(false);
            ShowPreview(button, track);
            MovePreview(args);
        }
        MovePreview(args);
    }

    private async void OnReleased(object sender, PointerRoutedEventArgs args)
    {
        try { host?.ReleasePointerCapture(args.Pointer); } catch { }
        SetScrollEnabled?.Invoke(true);
        HidePreview();
        PreviewHost?.Children.Clear();
        if (button is not null)
            button.Opacity = 1;
        var sourceButton = button;
        var sourceTrack = track;
        var wasDragging = dragging;
        button = null;
        track = null;
        dragging = false;
        host = null;
        if (!wasDragging || sourceButton is null || sourceTrack is null) return;
        IgnoreNextClick = true;
        args.Handled = true;
        var target = FindTrackButtonAt(args.GetCurrentPoint(null).Position, sourceButton);
        if (target?.Tag is not CatalogTrack targetTrack || ReferenceEquals(targetTrack, sourceTrack)) return;
        if (ReorderRequested is not null)
            await ReorderRequested(sourceTrack, targetTrack, IsPlayerPageVisible?.Invoke() == true);
    }

    private void ShowPreview(Button source, CatalogTrack sourceTrack)
    {
        if (PreviewHost is null) return;
        HidePreview();
        var art = new Border
        {
            Width = 72,
            Height = 72,
            CornerRadius = new CornerRadius(16),
            Background = FindArtBrush(source) ?? ThemeService.GetBrush("LeafSurfaceBrush"),
        };
        if (art.Background is not ImageBrush)
            _ = HomeShelfRenderer.LoadArtIntoBorderAsync(art, sourceTrack.ThumbnailUrl, sourceTrack.Href);
        var title = new TextBlock
        {
            Text = sourceTrack.Title,
            FontSize = 12,
            Foreground = ThemeService.GetBrush("LeafTextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = 132,
        };
        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(art);
        body.Children.Add(title);
        preview = new Border
        {
            Width = 148,
            Height = 118,
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(18),
            Background = ThemeService.GetBrush("LeafCreamBrush"),
            BorderBrush = ThemeService.GetBrush("LeafAccentBrush"),
            BorderThickness = new Thickness(1),
            Opacity = 0.94,
            Child = body,
            IsHitTestVisible = false,
        };
        PreviewHost.Children.Add(preview);
        preview.UpdateLayout();
    }

    private void MovePreview(PointerRoutedEventArgs args)
    {
        if (preview is null || PreviewHost is null) return;
        var point = args.GetCurrentPoint(PreviewHost).Position;
        var width = preview.ActualWidth > 0 ? preview.ActualWidth : 148;
        var height = preview.ActualHeight > 0 ? preview.ActualHeight : 118;
        Canvas.SetLeft(preview, point.X - width / 2);
        Canvas.SetTop(preview, point.Y - height / 2);
    }

    private void HidePreview()
    {
        if (PreviewHost is null || preview is null) return;
        PreviewHost.Children.Remove(preview);
        preview = null;
    }

    private static Brush? FindArtBrush(DependencyObject root)
    {
        if (root is Border border && border.Background is ImageBrush image)
            return new ImageBrush { ImageSource = image.ImageSource, Stretch = Stretch.UniformToFill };
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var found = FindArtBrush(VisualTreeHelper.GetChild(root, index));
            if (found is not null) return found;
        }
        return null;
    }

    private Button? FindTrackButtonAt(Windows.Foundation.Point point, Button? source)
    {
        var root = FindRoot?.Invoke();
        if (root is null) return null;
        foreach (var element in VisualTreeHelper.FindElementsInHostCoordinates(point, root))
        {
            var current = element as DependencyObject;
            while (current is not null)
            {
                if (current is Button candidate && (source is null || !ReferenceEquals(candidate, source)) && candidate.Tag is CatalogTrack)
                    return candidate;
                current = VisualTreeHelper.GetParent(current);
            }
        }

        foreach (var candidate in FindTrackButtons(root))
        {
            if (source is not null && ReferenceEquals(candidate, source)) continue;
            var transform = candidate.TransformToVisual(null);
            var bounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, candidate.ActualWidth, candidate.ActualHeight));
            if (bounds.Contains(point)) return candidate;
        }
        return null;
    }

    private static IEnumerable<Button> FindTrackButtons(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Button button && button.Tag is CatalogTrack)
                yield return button;
            foreach (var nested in FindTrackButtons(child))
                yield return nested;
        }
    }
}
