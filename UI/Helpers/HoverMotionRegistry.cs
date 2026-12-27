using System.Text.Json;
using leaftube.Plugins;

namespace leaftube.UI.Helpers;

internal static class HoverMotionRegistry
{
    private static readonly Dictionary<string, HoverMotionProfile> profiles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<HoverMotionKind, HoverMotionProfile> builtIn = new()
    {
        [HoverMotionKind.Parabola] = new HoverMotionProfile
        {
            Id = "parabola",
            Name = "parabola",
            Lift = 10,
            Scale = 1,
            Rotation = 0,
            DurationMs = 720,
            Easing = "parabola",
        },
        [HoverMotionKind.Arc] = new HoverMotionProfile
        {
            Id = "arc",
            Name = "arc",
            Lift = 0,
            Scale = 1.03,
            Rotation = 3.5,
            DurationMs = 680,
            Easing = "arc",
        },
        [HoverMotionKind.Scale] = new HoverMotionProfile
        {
            Id = "scale",
            Name = "scale",
            Lift = 0,
            Scale = 1.06,
            Rotation = 0,
            DurationMs = 640,
            Easing = "smooth",
        },
    };

    public static HoverMotionProfile Current { get; private set; } = builtIn[HoverMotionKind.Parabola];

    public static void Reload()
    {
        profiles.Clear();
        foreach (var pair in builtIn)
            profiles[pair.Value.Id] = pair.Value;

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
                if (profiles.ContainsKey(manifest.Id) && builtIn.Values.Any(profile => string.Equals(profile.Id, manifest.Id, StringComparison.OrdinalIgnoreCase)))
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
        Current = builtIn[HoverMotionKind.Parabola];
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
