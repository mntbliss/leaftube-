using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// A line of text that gets a dark background while it is on a banner, and looks like normal text below it.
internal sealed class BannerLabel(TextBlock text)
{
    private readonly Brush normalText = text.Foreground;

    public Border Element { get; } = new()
    {
        Child = text,
        Padding = new Thickness(8, 1, 8, 2),
        CornerRadius = new CornerRadius(9),
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    public void SetOnBanner(bool isOnBanner)
    {
        Element.Background = isOnBanner ? ThemeService.OverlayBadge : null;
        text.Foreground = isOnBanner ? ThemeService.GetBrush("LeafOverlayTextBrush") : normalText;
    }
}
