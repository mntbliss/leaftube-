using Microsoft.UI.Xaml.Controls;

namespace leaftube.Plugins;

public sealed class FolderPlugin : ILeafPlugin
{
    private readonly PluginManifest manifest;
    private readonly string folderPath;
    private readonly WebView2? webView;

    public FolderPlugin(PluginManifest manifest, string folderPath, WebView2? webView)
    {
        this.manifest = manifest;
        this.folderPath = folderPath;
        this.webView = webView;
        IsEnabled = manifest.EnabledByDefault;
    }

    public string Id => manifest.Id;
    public string Name => string.IsNullOrWhiteSpace(manifest.Name) ? manifest.Id : manifest.Name;
    public bool IsEnabled { get; private set; }

    public void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
        _ = ApplyAsync();
    }

    public async Task StartAsync()
    {
        await ApplyAsync();
    }

    public async Task ApplyAsync()
    {
        if (webView?.CoreWebView2 is null) return;
        var id = System.Text.Json.JsonSerializer.Serialize(manifest.Id);
        await webView.ExecuteScriptAsync($$"""
            (window.__leafPluginEnabled ??= {})[{{id}}] = {{(IsEnabled ? "true" : "false")}};
            """);
        if (!IsEnabled || string.IsNullOrWhiteSpace(manifest.Script)) return;
        var scriptPath = Path.Combine(folderPath, manifest.Script);
        if (!File.Exists(scriptPath)) return;
        // Once per page. A second run would add the listeners of the script again.
        var isFirstRun = await webView.ExecuteScriptAsync($$"""
            (() => {
              const loaded = window.__leafPluginLoaded ??= {};
              if (loaded[{{id}}]) return false;
              return loaded[{{id}}] = true;
            })()
            """);
        // In a function of its own, so two scripts can use the same names.
        if (isFirstRun == "true") await webView.ExecuteScriptAsync("(() => {\n" + await File.ReadAllTextAsync(scriptPath) + "\n})()");
    }

    public async Task OnNativeEventAsync(string eventName, string payloadJson)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(manifest.Script) || webView?.CoreWebView2 is null) return;
        var encodedEvent = System.Text.Json.JsonSerializer.Serialize(eventName);
        var encodedPayload = string.IsNullOrWhiteSpace(payloadJson) ? "null" : payloadJson;
        await webView.ExecuteScriptAsync($$"""
            (() => {
              window.dispatchEvent(new CustomEvent('leaf-native', { detail: { event: {{encodedEvent}}, payload: {{encodedPayload}}, plugin: {{System.Text.Json.JsonSerializer.Serialize(manifest.Id)}} } }));
            })()
            """);
    }

    public Task StopAsync()
    {
        IsEnabled = false;
        return Task.CompletedTask;
    }
}
