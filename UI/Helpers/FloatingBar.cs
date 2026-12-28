using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Shows a copy of a bar at the top of the page while the bar itself is scrolled away.
internal static class FloatingBar
{
    public const double TopSpace = 10;

    // The copy is there until the page of the bar goes away.
    public static void Attach(Panel overlay, FrameworkElement bar, FrameworkElement copy, EventCleanup cleanup)
    {
        copy.VerticalAlignment = VerticalAlignment.Top;
        copy.Margin = new Thickness(0, TopSpace, 0, 0);
        copy.Visibility = Visibility.Collapsed;
        ScrollViewer? scroller = null;

        void Update(object? sender, ScrollViewerViewChangedEventArgs? args)
        {
            var top = bar.TransformToVisual(overlay).TransformPoint(default).Y;
            var isAway = top < TopSpace;
            copy.Visibility = isAway ? Visibility.Visible : Visibility.Collapsed;
            // Otherwise both are visible while the bar leaves the page.
            bar.Opacity = isAway ? 0 : 1;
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
