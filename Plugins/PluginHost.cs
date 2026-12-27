using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using leaftube.Models;

namespace leaftube.Plugins;

public sealed class PluginHost
{
    private readonly List<ILeafPlugin> plugins = [];

    public IReadOnlyList<ILeafPlugin> Plugins => plugins;

    public async Task LoadAsync(DiscordRichPresenceSettings discordSettings, WebView2 webView)
    {
        plugins.Clear();
        var discordPlugin = new DiscordPlugin(discordSettings);
        plugins.Add(discordPlugin);
        await discordPlugin.StartAsync();

        foreach (var folder in EnumeratePluginFolders())
        {
            var manifestPath = Path.Combine(folder, "plugin.json");
            if (!File.Exists(manifestPath)) continue;
            try
            {
                var manifest = JsonSerializer.Deserialize<PluginManifest>(await File.ReadAllTextAsync(manifestPath), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
                if (manifest is null || string.IsNullOrWhiteSpace(manifest.Id)) continue;
                if (plugins.Any(plugin => string.Equals(plugin.Id, manifest.Id, StringComparison.OrdinalIgnoreCase))) continue;
                var plugin = new FolderPlugin(manifest, folder, webView);
                plugins.Add(plugin);
                await plugin.StartAsync();
            }
            catch
            {
            }
        }
    }

    public ILeafPlugin? Find(string id) => plugins.FirstOrDefault(plugin => string.Equals(plugin.Id, id, StringComparison.OrdinalIgnoreCase));

    public async Task ApplyPageAsync()
    {
        foreach (var plugin in plugins.OfType<FolderPlugin>())
            await plugin.ApplyAsync();
    }

    public async Task NotifyNativeEventAsync(string eventName, string payloadJson = "null")
    {
        foreach (var plugin in plugins)
            await plugin.OnNativeEventAsync(eventName, payloadJson);
    }

    public async Task StopAllAsync()
    {
        foreach (var plugin in plugins)
            await plugin.StopAsync();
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
