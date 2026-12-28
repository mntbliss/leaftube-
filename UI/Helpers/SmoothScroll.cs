using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Lets a page or a row of cards glide instead of jumping. At its ends it gives way a little and comes back.
internal sealed class SmoothScroll : IDisposable
{
    // Higher is softer and slower. After three times this long the page is almost there.
    private const double GlideMs = 90;
    // While it is dragged it stays close to the mouse.
    private const double FollowMs = 35;
    private const double ReturnMs = 110;
    // How far the page can be pulled past its end, and how much of the wheel movement does that.
    private const double MaxPull = 44;
    private const double PullPart = 0.3;
    // A drag can pull it further, but never this far.
    private const double MaxDragPull = 110;
    // After a slow frame it moves on from where it was instead of jumping.
    private const double MaxFrameMs = 50;
    private const double Close = 0.3;

    private readonly ScrollViewer scroller;
    private readonly UIElement content;
    private readonly bool isSideways;
    private readonly PointerEventHandler pressedHandler;
    private Panel? wheelPanel;
    private bool isDisposed;
    private bool isMoving;
    private bool isHeld;
    private TimeSpan? lastFrame;
    // Both can be a little outside of the content while it is pulled past its end.
    private double position;
    private double target;

    public SmoothScroll(ScrollViewer scroller, bool isSideways = false)
    {
        this.scroller = scroller;
        this.isSideways = isSideways;
        content = (UIElement)scroller.Content;
        ElementCompositionPreview.SetIsTranslationEnabled(content, true);
        // The scroll bar or a click takes over.
        pressedHandler = OnPressed;
        scroller.AddHandler(UIElement.PointerPressedEvent, pressedHandler, true);
    }

    // A page can be closed during a drag. Without this the row would move forever and stay in memory.
    public void Dispose()
    {
        isDisposed = true;
        Stop();
        scroller.RemoveHandler(UIElement.PointerPressedEvent, pressedHandler);
        if (wheelPanel is not null) wheelPanel.PointerWheelChanged -= OnWheel;
        wheelPanel = null;
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e) => Stop();

    public ScrollViewer Scroller => scroller;

    // The wheel has to be taken from the content, because the scroller would jump by itself before its own event.
    public void TakeWheel(Panel content)
    {
        // Makes the gaps a part of the content for the mouse.
        content.Background ??= new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        content.PointerWheelChanged += OnWheel;
        wheelPanel = content;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e) => ScrollByWheel(e);

    public void ScrollByWheel(PointerRoutedEventArgs args)
    {
        var wheel = args.GetCurrentPoint(scroller).Properties;
        args.Handled = true;
        if (!wheel.IsHorizontalMouseWheel) ScrollBy(-wheel.MouseWheelDelta);
    }

    public double Offset => isSideways ? scroller.HorizontalOffset : scroller.VerticalOffset;

    public double End => isSideways ? scroller.ScrollableWidth : scroller.ScrollableHeight;

    public void ScrollBy(double distance)
    {
        var end = End;
        if (end <= 0) return;
        Start();
        var next = target + distance;
        if (next > end) next = end + Pull(Math.Max(target, end) - end, next - Math.Max(target, end));
        else if (next < 0) next = -Pull(-Math.Min(target, 0), Math.Min(target, 0) - next);
        target = next;
    }

    // For a drag. The further it is past an end, the less it follows. It stays there until Release.
    public void HoldAt(double offset)
    {
        Start();
        isHeld = true;
        var inside = Math.Clamp(offset, 0, End);
        var outside = offset - inside;
        target = inside + outside * MaxDragPull / (Math.Abs(outside) + MaxDragPull * 2);
    }

    // Ends a drag and glides on this far.
    public void Release(double glide)
    {
        isHeld = false;
        if (glide != 0) ScrollBy(glide);
    }

    // Also ends a glide that is still going somewhere else.
    public void GlideTo(double offset)
    {
        Start();
        isHeld = false;
        target = offset;
    }

    // Without gliding, for a new page.
    public void JumpTo(double offset)
    {
        Stop();
        ChangeView(offset);
    }

    private void Start()
    {
        if (isMoving || isDisposed) return;
        position = target = Offset;
        lastFrame = null;
        isMoving = true;
        CompositionTarget.Rendering += OnFrame;
    }

    private void ChangeView(double offset) =>
        scroller.ChangeView(isSideways ? offset : null, isSideways ? null : offset, null, true);

    private static double Pull(double pulled, double distance) => Math.Min(MaxPull, pulled + distance * PullPart);

    private void OnFrame(object? sender, object args)
    {
        var time = ((RenderingEventArgs)args).RenderingTime;
        var passed = lastFrame is { } last ? Math.Min(MaxFrameMs, (time - last).TotalMilliseconds) : 0;
        lastFrame = time;
        if (passed <= 0) return;

        // More cards can load meanwhile.
        var end = End;
        target = Math.Clamp(target, -MaxDragPull, end + MaxDragPull);
        position = Math.Clamp(position, -MaxDragPull, end + MaxDragPull);
        position += (target - position) * Part(passed, isHeld ? FollowMs : GlideMs);
        var inside = Math.Clamp(target, 0, end);
        if (!isHeld) target += (inside - target) * Part(passed, ReturnMs);
        if (!isHeld && Math.Abs(inside - position) < Close && Math.Abs(inside - target) < Close)
        {
            JumpTo(inside);
            return;
        }
        var offset = Math.Clamp(position, 0, end);
        ChangeView(offset);
        SetPull(offset - position);
    }

    // The same movement on slow and fast screens.
    private static double Part(double passedMs, double durationMs) => 1 - Math.Exp(-passedMs / durationMs);

    private void Stop()
    {
        if (!isMoving) return;
        isMoving = isHeld = false;
        CompositionTarget.Rendering -= OnFrame;
        SetPull(0);
    }

    private void SetPull(double distance) =>
        ElementCompositionPreview.GetElementVisual(content).Properties.InsertVector3("Translation", isSideways ? new Vector3((float)distance, 0, 0) : new Vector3(0, (float)distance, 0));
}
