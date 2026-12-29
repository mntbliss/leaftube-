using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Shows a copy of a bar at the top of the page while the bar itself is scrolled away.
internal static class FloatingBar
{
    public const double TopSpace = 10;
    // Higher is softer. It matters when the page jumps, because a normal scroll is already smooth.
    private const double FollowMs = 90;
    private const double MaxFrameMs = 50;
    private const double Close = 0.002;

    // The copy is there until the page of the bar goes away. Both must look the same, so nobody sees when one takes over.
    // showJoined gets 0 until the bar is scrolled joinFrom past the top, then up to 1 at joinTo.
    public static void Attach(Panel overlay, FrameworkElement bar, FrameworkElement copy, double joinFrom, double joinTo, Action<double> showJoined, EventCleanup cleanup)
    {
        copy.VerticalAlignment = VerticalAlignment.Top;
        copy.Margin = new Thickness(0, TopSpace, 0, 0);
        copy.Visibility = Visibility.Collapsed;
        ScrollViewer? scroller = null;
        var joined = 0d;
        var target = 0d;
        var isMoving = false;
        TimeSpan? lastFrame = null;

        void Update(object? sender, ScrollViewerViewChangedEventArgs? args)
        {
            if (scroller?.Content is not UIElement content) return;
            // Its place on the screen is still the old one right after a jump.
            var top = bar.TransformToVisual(content).TransformPoint(default).Y - scroller.VerticalOffset;
            var isAway = top < TopSpace;
            copy.Visibility = isAway ? Visibility.Visible : Visibility.Collapsed;
            // Otherwise both are visible while the bar leaves the page.
            bar.Opacity = isAway ? 0 : 1;
            var part = Math.Clamp((TopSpace - top - joinFrom) / (joinTo - joinFrom), 0, 1);
            // Slow at both ends.
            target = part * part * (3 - 2 * part);
            if (isMoving || Math.Abs(target - joined) < Close) return;
            isMoving = true;
            lastFrame = null;
            CompositionTarget.Rendering += OnFrame;
        }

        void OnFrame(object? sender, object args)
        {
            var time = ((RenderingEventArgs)args).RenderingTime;
            var passed = lastFrame is { } last ? Math.Min(MaxFrameMs, (time - last).TotalMilliseconds) : 0;
            lastFrame = time;
            joined += (target - joined) * (1 - Math.Exp(-passed / FollowMs));
            if (Math.Abs(target - joined) < Close)
            {
                joined = target;
                Stop();
            }
            showJoined(joined);
        }

        void Stop()
        {
            if (!isMoving) return;
            isMoving = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (scroller is not null || FindScroller(bar) is not { } found) return;
            scroller = found;
            scroller.ViewChanged += Update;
            overlay.Children.Add(copy);
            Update(null, null);
        }

        void Release()
        {
            Stop();
            bar.Loaded -= OnLoaded;
            if (scroller is not null) scroller.ViewChanged -= Update;
            scroller = null;
            overlay.Children.Remove(copy);
        }

        bar.Loaded += OnLoaded;
        cleanup.Add(Release);
    }

    private static ScrollViewer? FindScroller(DependencyObject? node)
    {
        while (node is not null and not ScrollViewer) node = VisualTreeHelper.GetParent(node);
        return node as ScrollViewer;
    }
}
