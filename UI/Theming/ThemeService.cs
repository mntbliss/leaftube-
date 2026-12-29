using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Theming;

// Every themed element shares the brushes in LeafTheme.xaml. Changing their colors recolors the whole app.
internal static partial class ThemeService
{
    private const double DefaultVideoCornerRadius = 28;
    private const double DefaultInactiveGrayscalePercent = 50;

    private const byte FadeEndAlpha = 230;
    private const byte BadgeAlpha = 210;
    private const byte AcrylicPanelAlpha = 120;

    private const double DangerContrast = 3;
    // Further than this it would not look red anymore.
    private const double MostDangerTint = 0.7;
    private static readonly Windows.UI.Color DangerRed = Windows.UI.Color.FromArgb(255, 235, 70, 84);
    private static readonly Windows.UI.Color DeepRed = Windows.UI.Color.FromArgb(255, 140, 0, 24);

    private static ResourceDictionary? brushes;

    public static ThemeChoice Current { get; private set; } = new(ThemeCatalog.LightId, ThemeCatalog.LightId, ThemeCatalog.LightId, "");
    // Set this before Apply.
    public static bool IsAcrylic { get; set; }
    public static bool IsDark => Current.BaseId == ThemeCatalog.DarkId;
    // See-through forms of the overlay color. Cards share them too, so a theme change does not have to build the page again.
    public static LinearGradientBrush OverlayFade { get; } = new()
    {
        StartPoint = new Windows.Foundation.Point(0.5, 0),
        EndPoint = new Windows.Foundation.Point(0.5, 1),
        GradientStops = { new GradientStop { Offset = 0 }, new GradientStop { Offset = 1 } },
    };
    public static SolidColorBrush OverlayBadge { get; } = new();
    // From 0 to 1. Null when the theme does not set it.
    public static double? WindowOpacity { get; private set; }
    public static double VideoCornerRadius { get; private set; } = DefaultVideoCornerRadius;

    public static void Apply(string? themeId)
    {
        Current = ThemeCatalog.Resolve(themeId);
        var values = ReadValues(Current);

        foreach (var token in ThemeTokens.Colors)
        {
            if (!values.TryGetValue(token.CssName, out var value) || !TryParseColor(value, out var color)) continue;
            foreach (var brushKey in token.FollowingBrushKeys.Prepend(token.BrushKey))
                GetBrush(brushKey).Color = color;
        }

        WindowOpacity = values.ContainsKey(ThemeTokens.WindowOpacity) ? ReadPercent(values, ThemeTokens.WindowOpacity, 100) / 100 : null;
        var panelAlpha = WindowOpacity is { } opacity ? (byte)Math.Round(opacity * 255) : AcrylicPanelAlpha;
        GetBrush("LeafPageBrush").Color = IsAcrylic ? Microsoft.UI.Colors.Transparent : GetColor("LeafBackgroundBrush");
        GetBrush("LeafPanelBrush").Color = IsAcrylic ? GetColor("LeafSurfaceBrush", panelAlpha) : GetColor("LeafSurfaceBrush");

        GetBrush("LeafDangerBrush").Color = ReadableRed(GetColor("LeafSurfaceBrush"));

        OverlayFade.GradientStops[0].Color = GetColor("LeafOverlayBrush", alpha: 0);
        OverlayFade.GradientStops[1].Color = GetColor("LeafOverlayBrush", FadeEndAlpha);
        OverlayBadge.Color = GetColor("LeafOverlayBrush", BadgeAlpha);

        var inactive = GetBrush("LeafButtonInactiveBrush");
        inactive.Color = ToGrayscale(inactive.Color, ReadPercent(values, ThemeTokens.InactiveGrayscale, DefaultInactiveGrayscalePercent) / 100);

        VideoCornerRadius = values.TryGetValue(ThemeTokens.VideoCornerRadius, out var radiusText)
            && double.TryParse(radiusText.Replace("px", ""), CultureInfo.InvariantCulture, out var radius)
            && radius >= 0
                ? radius
                : DefaultVideoCornerRadius;
    }

    // The two colors that show a theme in the settings without switching to it.
    public static (Windows.UI.Color Background, Windows.UI.Color Accent) ReadPreview(ThemeChoice theme)
    {
        var values = ReadValues(theme);
        return (ReadColor("--background-color"), ReadColor("--accent-color"));

        Windows.UI.Color ReadColor(string name) =>
            values.TryGetValue(name, out var text) && TryParseColor(text, out var color) ? color : default;
    }

    // A theme may set only a few colors. The rest come from the light or dark theme it is based on.
    private static Dictionary<string, string> ReadValues(ThemeChoice theme)
    {
        var values = ReadCss(ThemeCatalog.Resolve(theme.BaseId).CssPath);
        foreach (var (name, value) in ReadCss(theme.CssPath)) values[name] = value;
        return values;
    }

    // Accent colors are dark in some themes and light in others.
    public static Brush MostReadable(Brush background, Brush first, Brush second)
    {
        static double Light(Brush brush) => brush is SolidColorBrush { Color: var color } ? color.R * 0.299 + color.G * 0.587 + color.B * 0.114 : 0;
        return Math.Abs(Light(first) - Light(background)) >= Math.Abs(Light(second) - Light(background)) ? first : second;
    }

    // Goes from red to a deep red on a light surface and to white on a dark one, until it stands out enough.
    internal static Windows.UI.Color ReadableRed(Windows.UI.Color surface)
    {
        var surfaceLight = Luminance(surface);
        var end = (surfaceLight + 0.05) / 0.05 > 1.05 / (surfaceLight + 0.05) ? DeepRed : Microsoft.UI.Colors.White;
        var color = DangerRed;
        for (var tint = 0.05; tint <= MostDangerTint && Contrast(Luminance(color), surfaceLight) < DangerContrast; tint += 0.05)
            color = Windows.UI.Color.FromArgb(255, Mix(DangerRed.R, end.R, tint), Mix(DangerRed.G, end.G, tint), Mix(DangerRed.B, end.B, tint));
        return color;

        static byte Mix(byte from, byte to, double tint) => (byte)Math.Round(from + (to - from) * tint);
    }

    // How bright a color looks, from 0 to 1, as the web standard for readable text defines it.
    private static double Luminance(Windows.UI.Color color)
    {
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

        static double Linear(byte channel)
        {
            var value = channel / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    private static double Contrast(double first, double second) => (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);

    public static SolidColorBrush GetBrush(string key)
    {
        brushes ??= Application.Current.Resources.MergedDictionaries.First(dictionary => dictionary.ContainsKey(ThemeTokens.Colors[0].BrushKey));
        return (SolidColorBrush)brushes[key];
    }

    public static Windows.UI.Color GetColor(string key) => GetBrush(key).Color;

    public static Windows.UI.Color GetColor(string key, byte alpha)
    {
        var color = GetColor(key);
        return Windows.UI.Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    public static string ToCss(Windows.UI.Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static void ApplyElementTheme(FrameworkElement root) =>
        root.RequestedTheme = IsDark ? ElementTheme.Dark : ElementTheme.Light;

    private static double ReadPercent(Dictionary<string, string> values, string name, double fallback) =>
        values.TryGetValue(name, out var text) && double.TryParse(text.TrimEnd('%'), CultureInfo.InvariantCulture, out var percent)
            ? Math.Clamp(percent, 0, 100)
            : fallback;

    // Same as grayscale() in css: 0 keeps the color, 1 makes it fully gray.
    private static Windows.UI.Color ToGrayscale(Windows.UI.Color color, double amount)
    {
        var gray = 0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B;
        byte Mix(byte channel) => (byte)Math.Round(channel + (gray - channel) * amount);
        return Windows.UI.Color.FromArgb(color.A, Mix(color.R), Mix(color.G), Mix(color.B));
    }

    private static Dictionary<string, string> ReadCss(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var css = CommentPattern().Replace(File.ReadAllText(path), "");
            foreach (Match match in DeclarationPattern().Matches(css))
                values[match.Groups["name"].Value] = match.Groups["value"].Value.Trim();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ErrorLog.Write("theme css", exception);
        }
        return values;
    }

    // Same order as real css: #RGB, #RRGGBB or #RRGGBBAA.
    private static bool TryParseColor(string text, out Windows.UI.Color color)
    {
        color = default;
        var hex = text.TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(digit => $"{digit}{digit}"));
        if (hex.Length == 6) hex += "FF";
        if (hex.Length != 8 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)) return false;
        color = Windows.UI.Color.FromArgb((byte)value, (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8));
        return true;
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"(?<name>--[a-z0-9-]+)\s*:\s*(?<value>[^;}]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DeclarationPattern();
}
