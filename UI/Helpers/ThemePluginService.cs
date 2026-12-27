using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using leaftube.Plugins;

namespace leaftube.UI.Helpers;

internal sealed class ThemeChoice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Base { get; set; } = "light";
    public string FolderPath { get; set; } = "";
    public string ThemeFile { get; set; } = "theme.css";
}

internal static class ThemePluginService
{
    private static readonly Dictionary<string, Windows.UI.Color> lightDefaults = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Windows.UI.Color> darkDefaults = new(StringComparer.OrdinalIgnoreCase);
    private static bool captured;

    public static void CaptureDefaults()
    {
        if (captured) return;
        Capture("Light", lightDefaults);
        Capture("Dark", darkDefaults);
        captured = true;
    }

    public static List<ThemeChoice> ListThemes()
    {
        var themes = new List<ThemeChoice>
        {
            new() { Id = "light", Name = "light", Base = "light" },
            new() { Id = "dark", Name = "dark", Base = "dark" },
        };
        foreach (var folder in EnumeratePluginFolders())
        {
            var manifestPath = Path.Combine(folder, "plugin.json");
            if (!File.Exists(manifestPath)) continue;
            try
            {
                var manifest = System.Text.Json.JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
                if (manifest is null || !string.Equals(manifest.Kind, "theme", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(manifest.Id, "usertheme", StringComparison.OrdinalIgnoreCase) || string.Equals(manifest.Id, "theme-template", StringComparison.OrdinalIgnoreCase)) continue;
                if (themes.Any(theme => string.Equals(theme.Id, manifest.Id, StringComparison.OrdinalIgnoreCase))) continue;
                themes.Add(new ThemeChoice
                {
                    Id = manifest.Id,
                    Name = string.IsNullOrWhiteSpace(manifest.Name) ? manifest.Id : manifest.Name,
                    Base = string.Equals(manifest.Base, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light",
                    FolderPath = folder,
                    ThemeFile = string.IsNullOrWhiteSpace(manifest.Theme) ? "theme.css" : manifest.Theme,
                });
            }
            catch
            {
            }
        }
        return themes;
    }

    public static bool IsDark(string? themeName)
    {
        var theme = Resolve(themeName);
        return string.Equals(theme.Base, "dark", StringComparison.OrdinalIgnoreCase)
            || string.Equals(theme.Id, "dark", StringComparison.OrdinalIgnoreCase)
            || string.Equals(theme.Id, "dark-theme", StringComparison.OrdinalIgnoreCase);
    }

    public static ThemeChoice Resolve(string? themeName)
    {
        var id = string.IsNullOrWhiteSpace(themeName) ? "light" : themeName.Trim();
        if (string.Equals(id, "light-theme", StringComparison.OrdinalIgnoreCase)) id = "light";
        if (string.Equals(id, "dark-theme", StringComparison.OrdinalIgnoreCase)) id = "dark";
        return ListThemes().FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase))
            ?? ListThemes().First(theme => theme.Id == (IsBuiltInDark(themeName) ? "dark" : "light"));
    }

    public static double VideoCornerRadius { get; private set; } = 28;

    public static void Apply(string? themeName)
    {
        CaptureDefaults();
        RestoreDefaults();
        VideoCornerRadius = 28;
        var theme = Resolve(themeName);
        if (string.IsNullOrWhiteSpace(theme.FolderPath)) return;
        var cssPath = Path.Combine(theme.FolderPath, theme.ThemeFile);
        if (!File.Exists(cssPath)) return;
        var css = File.ReadAllText(cssPath);
        var tokens = ParseTokens(css);
        ApplyTokens(theme.Base, tokens);
        var radiusMatch = Regex.Match(css, @"--leaf-radius\s*:\s*([0-9.]+)", RegexOptions.IgnoreCase);
        if (radiusMatch.Success && double.TryParse(radiusMatch.Groups[1].Value, out var radius) && radius > 0)
            VideoCornerRadius = radius;
    }

    private static bool IsBuiltInDark(string? themeName) =>
        string.Equals(themeName, "dark", StringComparison.OrdinalIgnoreCase)
        || string.Equals(themeName, "dark-theme", StringComparison.OrdinalIgnoreCase);

    private static void Capture(string themeKey, Dictionary<string, Windows.UI.Color> target)
    {
        foreach (var mergedDictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (!mergedDictionary.ThemeDictionaries.TryGetValue(themeKey, out var themeDictionary)
                || themeDictionary is not ResourceDictionary resourceDictionary)
                continue;
            // Read the colors, not the brushes: a brush takes its color from the theme that is active, not from its own.
            foreach (var key in BrushKeys)
            {
                if (resourceDictionary.TryGetValue(key.Replace("Brush", "Color"), out var value) && value is Windows.UI.Color color)
                    target[key] = color;
            }
        }
    }

    private static void RestoreDefaults()
    {
        ApplyColors("Light", lightDefaults);
        ApplyColors("Dark", darkDefaults);
    }

    private static void ApplyTokens(string themeBase, Dictionary<string, Windows.UI.Color> tokens)
    {
        var themeKey = string.Equals(themeBase, "dark", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light";
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["--leaf-bg"] = "LeafBackgroundBrush",
            ["--leaf-surface"] = "LeafSurfaceBrush",
            ["--leaf-text"] = "LeafTextBrush",
            ["--leaf-accent"] = "LeafAccentBrush",
            ["--leaf-primary"] = "LeafPrimaryBrush",
            ["--leaf-deep"] = "LeafDeepBrush",
            ["--leaf-muted"] = "LeafMutedTextBrush",
            ["--leaf-border"] = "LeafBorderBrush",
            ["--leaf-cream"] = "LeafCreamBrush",
            ["--leaf-hover"] = "LeafSurfaceHoverBrush",
        };
        foreach (var mergedDictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (!mergedDictionary.ThemeDictionaries.TryGetValue(themeKey, out var themeDictionary)
                || themeDictionary is not ResourceDictionary resourceDictionary)
                continue;
            foreach (var pair in map)
            {
                if (!tokens.TryGetValue(pair.Key, out var color)) continue;
                if (resourceDictionary.TryGetValue(pair.Value, out var value) && value is SolidColorBrush brush)
                    brush.Color = color;
            }
        }
    }

    private static void ApplyColors(string themeKey, Dictionary<string, Windows.UI.Color> colors)
    {
        foreach (var mergedDictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (!mergedDictionary.ThemeDictionaries.TryGetValue(themeKey, out var themeDictionary)
                || themeDictionary is not ResourceDictionary resourceDictionary)
                continue;
            foreach (var pair in colors)
            {
                if (resourceDictionary.TryGetValue(pair.Key, out var value) && value is SolidColorBrush brush)
                    brush.Color = pair.Value;
            }
        }
    }

    private static Dictionary<string, Windows.UI.Color> ParseTokens(string css)
    {
        var tokens = new Dictionary<string, Windows.UI.Color>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in Regex.Matches(css, @"--leaf-[a-z0-9-]+\s*:\s*([^;]+);", RegexOptions.IgnoreCase))
        {
            var name = match.Value.Split(':')[0].Trim();
            if (TryParseColor(match.Groups[1].Value.Trim(), out var color))
                tokens[name] = color;
        }
        return tokens;
    }

    private static bool TryParseColor(string raw, out Windows.UI.Color color)
    {
        color = default;
        var value = raw.Trim();
        if (value.StartsWith('#'))
        {
            var hex = value[1..];
            if (hex.Length == 3)
                hex = string.Concat(hex.Select(ch => $"{ch}{ch}"));
            if (hex.Length == 6) hex = "FF" + hex;
            if (hex.Length != 8) return false;
            try
            {
                color = Windows.UI.Color.FromArgb(
                    Convert.ToByte(hex[..2], 16),
                    Convert.ToByte(hex[2..4], 16),
                    Convert.ToByte(hex[4..6], 16),
                    Convert.ToByte(hex[6..8], 16));
                return true;
            }
            catch
            {
                return false;
            }
        }
        return false;
    }

    private static readonly string[] BrushKeys =
    [
        "LeafPrimaryBrush",
        "LeafAccentBrush",
        "LeafBackgroundBrush",
        "LeafSurfaceBrush",
        "LeafSurfaceHoverBrush",
        "LeafDeepBrush",
        "LeafBorderBrush",
        "LeafTextBrush",
        "LeafMutedTextBrush",
        "LeafCreamBrush",
    ];

    private static IEnumerable<string> EnumeratePluginFolders()
    {
        var roots = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "plugins"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "plugins"),
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var folder in Directory.GetDirectories(root))
                yield return folder;
        }
    }
}
