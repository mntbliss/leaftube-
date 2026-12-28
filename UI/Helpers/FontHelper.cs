using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Put in the Tag of an element that shows a font. It keeps that font when the app font changes.
internal sealed record FontSample(string FontName);

internal static class FontHelper
{
    private const string DefaultFont = "Outfit";

    // The files of each font, in the order they are tried when one of them has no such letter.
    private static readonly Dictionary<string, (string File, string Family)[]> Fonts = new(StringComparer.OrdinalIgnoreCase)
    {
        [DefaultFont] = [("Outfit-Regular.ttf", "Outfit")],
        ["Manrope"] = [("Manrope-Regular.ttf", "Manrope")],
        ["Hachi Maru Pop"] = [("HachiMaruPop-Regular.ttf", "Hachi Maru Pop"), ("ZCOOLKuaiLe-Regular.ttf", "ZCOOL KuaiLe")],
        ["Itim"] = [("Itim-Regular.ttf", "Itim"), ("HachiMaruPop-Regular.ttf", "Hachi Maru Pop"), ("ZCOOLKuaiLe-Regular.ttf", "ZCOOL KuaiLe")],
        ["Darumadrop One"] = [("DarumadropOne-Regular.ttf", "Darumadrop One"), ("HachiMaruPop-Regular.ttf", "Hachi Maru Pop"), ("ZCOOLKuaiLe-Regular.ttf", "ZCOOL KuaiLe")],
        ["Zen Antique"] = [("ZenAntique-Regular.ttf", "Zen Antique")],
    };

    // Every new one loads its files again, and each page asks for one.
    private static readonly Dictionary<string, FontFamily> loaded = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] Options = [.. Fonts.Keys];

    public static FontFamily Resolve(string? fontName)
    {
        var name = fontName?.Trim() ?? "";
        if (!Fonts.TryGetValue(name, out var files)) files = Fonts[name = DefaultFont];
        if (loaded.TryGetValue(name, out var family)) return family;
        var sources = files
            .Where(font => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", font.File)))
            .Select(font => $"ms-appx:///Assets/fonts/{font.File}#{font.Family}")
            .ToList();
        return loaded[name] = new FontFamily(sources.Count > 0 ? string.Join(", ", sources) : files[0].Family);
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
        // A new button or scrolling row has no parts until it is drawn for the first time, so what is inside is found through its content.
        if (childCount == 0 && node is ContentControl { Content: DependencyObject content })
            ApplyCore(content, family);
        for (var index = 0; index < childCount; index++)
            ApplyCore(VisualTreeHelper.GetChild(node, index), family);
    }
}
