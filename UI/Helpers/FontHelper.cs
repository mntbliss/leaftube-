using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Put in the Tag of an element that shows a font. It keeps that font when the app font changes.
internal sealed record FontSample(string FontName);

internal static class FontHelper
{
    public static readonly string[] Options =
    [
        "Outfit",
        "Manrope",
    ];

    public static FontFamily Resolve(string? fontName)
    {
        var name = string.IsNullOrWhiteSpace(fontName) ? "Outfit" : fontName.Trim();
        if (!Options.Contains(name, StringComparer.OrdinalIgnoreCase))
            name = "Outfit";
        var file = name switch
        {
            "Manrope" => "Manrope-Regular.ttf",
            "Outfit" => "Outfit-Regular.ttf",
            _ => "Outfit-Regular.ttf",
        };
        if (!string.IsNullOrWhiteSpace(file))
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", file);
            if (File.Exists(path))
                return new FontFamily($"ms-appx:///Assets/fonts/{file}#{name}");
        }
        return new FontFamily(name);
    }

    public static void Apply(DependencyObject root, string? fontName)
    {
        ApplyCore(root, Resolve(fontName));
    }

    private static void ApplyCore(DependencyObject node, FontFamily family)
    {
        if (node is FrameworkElement { Tag: FontSample })
            return;
        if (node is TextBlock textBlock)
            textBlock.FontFamily = family;
        if (node is FontIcon)
            return;
        if (node is Control control)
            control.FontFamily = family;
        var childCount = VisualTreeHelper.GetChildrenCount(node);
        for (var index = 0; index < childCount; index++)
            ApplyCore(VisualTreeHelper.GetChild(node, index), family);
    }
}
