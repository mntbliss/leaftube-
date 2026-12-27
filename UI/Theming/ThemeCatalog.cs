using System.Text.Json;

namespace leaftube.UI.Theming;

internal sealed record ThemeChoice(string Id, string Name, string BaseId, string CssPath);

// Finds theme folders. Built-in and user themes are the same thing: a plugin.json and a css file.
internal static class ThemeCatalog
{
    public const string LightId = "light";
    public const string DarkId = "dark";
    public const string TemplateId = "usertheme";
    private const string LegacySuffix = "-theme";

    private const string NewThemeId = "my-theme";
    private const string NewThemeName = "my theme";

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly string UserRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "plugins");
    private static readonly string[] Roots = [Path.Combine(AppContext.BaseDirectory, "plugins"), UserRoot];

    public static List<ThemeChoice> List() => Roots
        .Where(Directory.Exists)
        .SelectMany(Directory.GetDirectories)
        .Select(ReadTheme)
        .OfType<ThemeChoice>()
        .Where(theme => !IsSame(theme.Id, TemplateId))
        .DistinctBy(theme => theme.Id, StringComparer.OrdinalIgnoreCase)
        .OrderBy(theme => IsSame(theme.Id, LightId) ? 0 : IsSame(theme.Id, DarkId) ? 1 : 2)
        .ThenBy(theme => theme.Name)
        .ToList();

    public static ThemeChoice Resolve(string? themeId)
    {
        var themes = List();
        var id = themeId?.Trim() ?? "";
        var shortId = id.EndsWith(LegacySuffix, StringComparison.OrdinalIgnoreCase) ? id[..^LegacySuffix.Length] : id;
        return themes.Find(theme => IsSame(theme.Id, id))
            ?? themes.Find(theme => IsSame(theme.Id, shortId))
            ?? themes.Find(theme => IsSame(theme.Id, LightId))
            ?? new ThemeChoice(LightId, LightId, LightId, "");
    }

    // Makes a theme of the user's own that starts with the colors of another one. Never writes over an existing folder.
    public static ThemeChoice CreateFrom(ThemeChoice source)
    {
        var usedIds = List().Select(theme => theme.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var number = 1;
        while (usedIds.Contains(IdOf(number)) || Directory.Exists(Path.Combine(UserRoot, IdOf(number)))) number++;

        var id = IdOf(number);
        var name = number == 1 ? NewThemeName : $"{NewThemeName} {number}";
        var folder = Path.Combine(UserRoot, id);
        var cssPath = Path.Combine(folder, "theme.css");
        Directory.CreateDirectory(folder);
        File.WriteAllText(cssPath, File.ReadAllText(source.CssPath));
        // Last, because a folder counts as a theme once it has this file.
        File.WriteAllText(Path.Combine(folder, "plugin.json"), JsonSerializer.Serialize(
            new { id, name, version = "1.0.0", enabledByDefault = false, kind = "theme", @base = source.BaseId, theme = "theme.css" }, WriteOptions));
        return new ThemeChoice(id, name, source.BaseId, cssPath);

        static string IdOf(int number) => number == 1 ? NewThemeId : $"{NewThemeId}-{number}";
    }

    public static bool IsSame(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static ThemeChoice? ReadTheme(string folder)
    {
        var manifestPath = Path.Combine(folder, "plugin.json");
        if (!File.Exists(manifestPath)) return null;
        try
        {
            var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), JsonOptions);
            if (manifest is null || !IsSame(manifest.Kind, "theme") || string.IsNullOrWhiteSpace(manifest.Id)) return null;
            return new ThemeChoice(
                manifest.Id,
                string.IsNullOrWhiteSpace(manifest.Name) ? manifest.Id : manifest.Name,
                IsSame(manifest.Base, DarkId) ? DarkId : LightId,
                Path.Combine(folder, string.IsNullOrWhiteSpace(manifest.Theme) ? "theme.css" : manifest.Theme));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ErrorLog.Write("theme " + manifestPath, exception);
            return null;
        }
    }
}
