using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace leaftube.UI.Helpers;

internal static class PointerBarHelper
{
    public static double FractionFromPointer(FrameworkElement host, PointerRoutedEventArgs args)
    {
        var width = host.ActualWidth;
        if (width <= 0) return 0;
        var pointerX = args.GetCurrentPoint(host).Position.X;
        return Math.Clamp(pointerX / width, 0, 1);
    }

    public static bool IsLeftButtonPressed(FrameworkElement host, PointerRoutedEventArgs args)
    {
        return args.GetCurrentPoint(host).Properties.IsLeftButtonPressed;
    }
}
