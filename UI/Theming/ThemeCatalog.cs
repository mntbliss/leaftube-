using System.Text.Json;

namespace leaftube.UI.Theming;

internal sealed record ThemeChoice(string Id, string Name, string BaseId, string CssPath);

// Finds theme folders. Built-in and user themes are the same thing: a plugin.json and a css file.
internal static class ThemeCatalog
{
    public const string LightId = "light";
    public const string DarkId = "dark";
    private const string TemplateId = "usertheme";
    private const string LegacySuffix = "-theme";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly string[] Roots =
    [
        Path.Combine(AppContext.BaseDirectory, "plugins"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "plugins"),
    ];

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
