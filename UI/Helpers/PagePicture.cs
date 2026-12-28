using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// A faint picture behind a whole page, so the theme color still shows. It stays in place while the page scrolls.
internal static class PagePicture
{
    // The picture is there as long as the owner, which is a part of the page, is on screen.
    public static void Attach(Panel backdrop, FrameworkElement owner, ImageSource picture, double opacity)
    {
        var layer = new Border
        {
            IsHitTestVisible = false,
            Opacity = opacity,
            Background = new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill },
        };
        owner.Loaded += (_, _) =>
        {
            if (!backdrop.Children.Contains(layer)) backdrop.Children.Add(layer);
        };
        owner.Unloaded += (_, _) => backdrop.Children.Remove(layer);
    }
}
