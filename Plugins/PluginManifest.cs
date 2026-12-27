namespace leaftube.Plugins;

public sealed class PluginManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public bool EnabledByDefault { get; set; } = true;
    public string? Script { get; set; }
    public string? Style { get; set; }
    public string Kind { get; set; } = "script";
    public string Base { get; set; } = "light";
    public string? Theme { get; set; }
}
