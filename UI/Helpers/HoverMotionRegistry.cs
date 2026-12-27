using System.Text.Json;
using leaftube.Plugins;

namespace leaftube.UI.Helpers;

internal static class HoverMotionRegistry
{
    private static readonly Dictionary<string, HoverMotionProfile> profiles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HoverMotionProfile scale = new()
    {
        Id = "scale",
        Name = "scale",
        Scale = 1.06,
        DurationMs = 640,
        Easing = "smooth",
    };
    private static readonly HoverMotionProfile arc = new()
    {
        Id = "arc",
        Name = "arc",
        Scale = 1.03,
        Rotation = 3.5,
        DurationMs = 680,
        Easing = "arc",
    };
    private static readonly HoverMotionProfile jump = new()
    {
        Id = "jump",
        Name = "jump",
        Scale = 1.02,
        DurationMs = 760,
        Pivot = "bottom",
        Steps =
        [
            new(0.16, ScaleX: 1.05, ScaleY: 0.93),
            new(0.42, Y: -14, ScaleX: 0.98, ScaleY: 1.03),
            new(0.64, ScaleX: 1.04, ScaleY: 0.95),
            new(0.82, Y: -5, ScaleX: 1, ScaleY: 1.02),
        ],
    };
    private static readonly HoverMotionProfile droplet = new()
    {
        Id = "droplet",
        Name = "droplet",
        Scale = 1.03,
        DurationMs = 820,
        Steps =
        [
            new(0.2, Y: -3, ScaleX: 0.93, ScaleY: 1.06),
            new(0.42, ScaleX: 1.08, ScaleY: 0.93),
            new(0.62, ScaleX: 0.98, ScaleY: 1.05),
            new(0.82, ScaleX: 1.04, ScaleY: 1.01),
        ],
    };
    private static readonly HoverMotionProfile puzzle = new()
    {
        Id = "puzzle",
        Name = "puzzle",
        Scale = 1.03,
        DurationMs = 760,
        Steps =
        [
            new(0.3, X: 6, Y: -9, ScaleX: 1.05, ScaleY: 1.05, Rotation: 6),
            new(0.58, X: -3, Y: -5, ScaleX: 1.05, ScaleY: 1.05, Rotation: -4),
            new(0.8, ScaleX: 0.98, ScaleY: 0.98),
        ],
    };
    private static readonly HoverMotionProfile heartbeat = new()
    {
        Id = "heartbeat",
        Name = "heartbeat",
        Scale = 1.03,
        DurationMs = 820,
        Steps =
        [
            new(0.18, ScaleX: 1.06, ScaleY: 1.06),
            new(0.36, ScaleX: 1, ScaleY: 1),
            new(0.54, ScaleX: 1.08, ScaleY: 1.08),
            new(0.76, ScaleX: 1.01, ScaleY: 1.01),
        ],
    };
    private static readonly HoverMotionProfile[] builtIn = [scale, arc, jump, droplet, puzzle, heartbeat];

    public static HoverMotionProfile Current { get; private set; } = scale;

    public static void Reload()
    {
        profiles.Clear();
        foreach (var profile in builtIn)
            profiles[profile.Id] = profile;

        foreach (var folder in EnumeratePluginFolders())
        {
            var manifestPath = Path.Combine(folder, "plugin.json");
            var hoverPath = Path.Combine(folder, "hover.json");
            if (!File.Exists(manifestPath) || !File.Exists(hoverPath)) continue;
            try
            {
                var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(manifestPath), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
                if (manifest is null || string.IsNullOrWhiteSpace(manifest.Id)) continue;
                if (!string.Equals(manifest.Kind, "motion", StringComparison.OrdinalIgnoreCase)) continue;
                if (builtIn.Any(profile => string.Equals(profile.Id, manifest.Id, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var hover = JsonSerializer.Deserialize<HoverMotionProfile>(File.ReadAllText(hoverPath), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
                if (hover is null) continue;
                hover.Id = manifest.Id;
                hover.Name = string.IsNullOrWhiteSpace(manifest.Name) ? manifest.Id : manifest.Name;
                hover.DurationMs = Math.Clamp(hover.DurationMs <= 0 ? 720 : hover.DurationMs, 240, 1600);
                hover.Scale = hover.Scale <= 0 ? 1 : hover.Scale;
                hover.Steps = [.. hover.Steps.Where(step => step.At is > 0 and < 1).OrderBy(step => step.At)];
                profiles[hover.Id] = hover;
            }
            catch
            {
            }
        }
    }

    public static IReadOnlyList<HoverMotionProfile> List()
    {
        if (profiles.Count == 0) Reload();
        return profiles.Values.ToList();
    }

    public static void Select(string? id)
    {
        if (profiles.Count == 0) Reload();
        if (!string.IsNullOrWhiteSpace(id) && profiles.TryGetValue(id, out var profile))
        {
            Current = profile;
            return;
        }
        Current = scale;
    }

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
