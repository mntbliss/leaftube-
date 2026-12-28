using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;

namespace leaftube.UI.Helpers;

// The playlists on home. Only the first one is visible. The others slide out from behind it while the mouse is on the row.
internal sealed class PlaylistFan
{
    private const int OpenMs = 380;
    private const int CloseMs = 260;
    private const int DelayStepMs = 28;
    private const int DelayedCards = 8;
    // Cards further away than this are outside of the window anyway.
    private const float MaxDistance = 1600;

    private readonly List<Grid> hiddenCards = [];
    private readonly SmoothScroll scroll;
    private readonly CompositionEasingFunction easing;
    private bool isOpen;
    private bool isMouseOutside;

    public PlaylistFan(IEnumerable<Button> cards, PointerEventHandler pageWheelHandler, EventCleanup cleanup)
    {
        Grid? firstCard = null;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = HomeShelfRenderer.CardSpacing };
        foreach (var card in cards)
        {
            // Cards move by themselves when hovered, so the sliding is done by a box around each of them.
            var box = new Grid { Children = { card } };
            // Every card comes out from under the one before it.
            Canvas.SetZIndex(box, -row.Children.Count);
            row.Children.Add(box);
            if (row.Children.Count == 1)
            {
                firstCard = box;
                box.PointerEntered += OnFirstCardEntered;
                continue;
            }
            box.IsHitTestVisible = false;
            ElementCompositionPreview.SetIsTranslationEnabled(box, true);
            ElementCompositionPreview.GetElementVisual(box).Opacity = 0;
            hiddenCards.Add(box);
        }
        scroll = HomeShelfRenderer.CreateSidewaysScroller(row, pageWheelHandler, CanMove, cleanup, CloseIfOutside);
        easing = ElementCompositionPreview.GetElementVisual(row).Compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.8f), new Vector2(0.2f, 1));
        // The background makes the gaps between the cards a part of the row for the mouse.
        Element = new Grid { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { scroll.Scroller } };
        cleanup.Hover(Element, OnEntered, OnExited);
        row.Loaded += OnRowLoaded;
        cleanup.Add(Unsubscribe);

        void Unsubscribe()
        {
            row.Loaded -= OnRowLoaded;
            if (firstCard is not null) firstCard.PointerEntered -= OnFirstCardEntered;
        }
    }

    public Grid Element { get; }

    private bool CanMove() => isOpen;

    private void OnFirstCardEntered(object sender, PointerRoutedEventArgs e) => SetOpen(true);

    private void OnEntered(object sender, PointerRoutedEventArgs e)
    {
        isMouseOutside = false;
        // A click while the row was closing stops it halfway, with the first card out of sight.
        if (!isOpen) scroll.GlideTo(0);
    }

    private void OnExited(object sender, PointerRoutedEventArgs e)
    {
        isMouseOutside = true;
        // A drag can go outside of the row. It stays open until the mouse lets go.
        if (!RowDrag.IsDragging) CloseIfOutside();
    }

    private void OnRowLoaded(object sender, RoutedEventArgs e)
    {
        if (isOpen) return;
        foreach (var box in hiddenCards)
            ElementCompositionPreview.GetElementVisual(box).Properties.InsertVector3("Translation", BehindFirst(box));
    }

    private void CloseIfOutside()
    {
        if (isMouseOutside) SetOpen(false);
    }

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        if (!open) scroll.GlideTo(0);
        for (var index = 0; index < hiddenCards.Count; index++)
        {
            var box = hiddenCards[index];
            box.IsHitTestVisible = open;
            var visual = ElementCompositionPreview.GetElementVisual(box);
            var delay = TimeSpan.FromMilliseconds(open ? Math.Min(index, DelayedCards) * DelayStepMs : 0);
            var duration = TimeSpan.FromMilliseconds(open ? OpenMs : CloseMs);

            var slide = visual.Compositor.CreateVector3KeyFrameAnimation();
            slide.InsertKeyFrame(1, open ? Vector3.Zero : BehindFirst(box), easing);
            slide.Duration = duration;
            slide.DelayTime = delay;
            visual.StartAnimation("Translation", slide);

            var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1, open ? 1 : 0, easing);
            fade.Duration = duration;
            fade.DelayTime = delay;
            visual.StartAnimation("Opacity", fade);
        }
    }

    private static Vector3 BehindFirst(Grid box) => new(-Math.Min(box.ActualOffset.X, MaxDistance), 0, 0);
}
