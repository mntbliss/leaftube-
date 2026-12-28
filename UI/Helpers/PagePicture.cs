using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// A faint picture behind a whole page, so the theme color still shows. It stays in place while the page scrolls.
internal static class PagePicture
{
    // The picture is there until its page goes away.
    public static void Attach(Panel backdrop, ImageSource picture, double opacity, EventCleanup cleanup)
    {
        var layer = new Border
        {
            IsHitTestVisible = false,
            Opacity = opacity,
            Background = new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill },
        };
        backdrop.Children.Add(layer);
        cleanup.Add(Release);

        void Release() => backdrop.Children.Remove(layer);
    }
}
