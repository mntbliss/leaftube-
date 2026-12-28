using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace leaftube.UI.Helpers;

// Moves a row of cards sideways while the mouse drags it. The row glides on a little after a quick drag.
internal sealed class RowDrag : IDisposable
{
    // Less than this is a click with a shaky hand.
    private const double StartDistance = 8;
    private const double GlideMs = 260;
    private const double MaxGlide = 900;
    // A mouse that stopped before the button came up does not make the row glide.
    private const long GlideWithinMs = 60;

    private readonly StackPanel row;
    private readonly SmoothScroll scroll;
    private readonly Func<bool> canMove;
    private readonly Action? dragEnded;
    private readonly PointerEventHandler pressedHandler;
    private readonly PointerEventHandler movedHandler;
    private readonly PointerEventHandler releasedHandler;
    private bool isPressed;
    private bool isMoving;
    private double startX;
    private double startY;
    private double startOffset;
    private double lastX;
    private long lastTime;
    // In pixels per millisecond.
    private double speed;

    public RowDrag(StackPanel row, SmoothScroll scroll, Func<bool> canMove, Action? dragEnded)
    {
        this.row = row;
        this.scroll = scroll;
        this.canMove = canMove;
        this.dragEnded = dragEnded;
        // The cards are buttons, which keep these events for themselves otherwise.
        pressedHandler = OnPressed;
        movedHandler = OnMoved;
        releasedHandler = OnReleased;
        row.AddHandler(UIElement.PointerPressedEvent, pressedHandler, true);
        row.AddHandler(UIElement.PointerMovedEvent, movedHandler, true);
        row.AddHandler(UIElement.PointerReleasedEvent, releasedHandler, true);
        row.PointerCaptureLost += OnCaptureLost;
    }

    public void Dispose()
    {
        row.RemoveHandler(UIElement.PointerPressedEvent, pressedHandler);
        row.RemoveHandler(UIElement.PointerMovedEvent, movedHandler);
        row.RemoveHandler(UIElement.PointerReleasedEvent, releasedHandler);
        row.PointerCaptureLost -= OnCaptureLost;
        // The end of a drag is not heard anymore, and cards would ignore clicks without this.
        if (isMoving) IsDragging = false;
        isPressed = isMoving = false;
    }

    // True until the mouse button is up and the card under it had its chance to click.
    public static bool IsDragging { get; private set; }

    private void OnPressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(null);
        // Fingers already move the row by themselves.
        if (args.Pointer.PointerDeviceType != PointerDeviceType.Mouse || !point.Properties.IsLeftButtonPressed) return;
        isPressed = true;
        startX = lastX = point.Position.X;
        startY = point.Position.Y;
        startOffset = scroll.Offset;
        lastTime = Environment.TickCount64;
        speed = 0;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs args)
    {
        if (!isPressed) return;
        var point = args.GetCurrentPoint(null);
        if (!point.Properties.IsLeftButtonPressed || !canMove())
        {
            Stop();
            return;
        }
        var x = point.Position.X;
        if (!isMoving)
        {
            var moved = Math.Abs(x - startX);
            if (moved < StartDistance || moved < Math.Abs(point.Position.Y - startY) || scroll.End <= 0) return;
            isMoving = IsDragging = true;
            // From here, so the row does not jump by the distance of the start.
            startX = lastX = x;
            // Takes the mouse from the card, so it is not clicked, and follows it outside of the row.
            row.CapturePointer(args.Pointer);
        }
        var now = Environment.TickCount64;
        if (now > lastTime)
        {
            speed = speed * 0.4 + (lastX - x) / (now - lastTime) * 0.6;
            lastTime = now;
            lastX = x;
        }
        scroll.HoldAt(startOffset + startX - x);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs args)
    {
        var hasSpeed = isMoving && Environment.TickCount64 - lastTime < GlideWithinMs;
        Stop(hasSpeed ? Math.Clamp(speed * GlideMs, -MaxGlide, MaxGlide) : 0);
        row.ReleasePointerCapture(args.Pointer);
    }

    private void OnCaptureLost(object sender, PointerRoutedEventArgs args)
    {
        // The card loses the mouse when the drag starts, and that arrives here too.
        if (ReferenceEquals(args.OriginalSource, row)) Stop();
    }

    private void Stop(double glide = 0)
    {
        isPressed = false;
        if (!isMoving) return;
        isMoving = false;
        scroll.Release(glide);
        // Later, because the click of the card can come after this.
        if (!row.DispatcherQueue.TryEnqueue(End)) End();
    }

    private void End()
    {
        IsDragging = false;
        dragEnded?.Invoke();
    }
}
