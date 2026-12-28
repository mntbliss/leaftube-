using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Shows a copy of a bar at the top of the page while the bar itself is scrolled away.
internal static class FloatingBar
{
    public const double TopSpace = 10;

    // The copy is there as long as the bar, which is a part of the page, is on screen.
    public static void Attach(Panel overlay, FrameworkElement bar, FrameworkElement copy)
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

        bar.Loaded += (_, _) =>
        {
            if (scroller is not null || FindScroller(bar) is not { } found) return;
            scroller = found;
            scroller.ViewChanged += Update;
            overlay.Children.Add(copy);
            Update(null, null);
        };
        bar.Unloaded += (_, _) =>
        {
            if (scroller is not null) scroller.ViewChanged -= Update;
            scroller = null;
            overlay.Children.Remove(copy);
        };
    }

    private static ScrollViewer? FindScroller(DependencyObject? node)
    {
        while (node is not null and not ScrollViewer) node = VisualTreeHelper.GetParent(node);
        return node as ScrollViewer;
    }
}
