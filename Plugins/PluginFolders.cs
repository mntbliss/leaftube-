namespace leaftube.Plugins;

// Plugins, themes and hover motions are all folders in one of these two places.
internal static class PluginFolders
{
    private static readonly string BuiltInRoot = Path.Combine(AppContext.BaseDirectory, "plugins");

    public static string UserRoot { get; } = AppFolder.PathOf("plugins");

    public static IEnumerable<string> All() => new[] { BuiltInRoot, UserRoot }
        .Where(Directory.Exists)
        .SelectMany(Directory.GetDirectories);
}
