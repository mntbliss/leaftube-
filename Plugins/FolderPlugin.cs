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
        var enabledLiteral = IsEnabled ? "true" : "false";
        await webView.ExecuteScriptAsync($$"""
            (() => {
              if (!window.__leafPluginEnabled) window.__leafPluginEnabled = {};
              window.__leafPluginEnabled['{{manifest.Id}}'] = {{enabledLiteral}};
            })()
            """);
        if (IsEnabled && !string.IsNullOrWhiteSpace(manifest.Script))
        {
            var scriptPath = Path.Combine(folderPath, manifest.Script);
            if (File.Exists(scriptPath))
                await webView.ExecuteScriptAsync(await File.ReadAllTextAsync(scriptPath));
        }
    }

    public async Task OnNativeEventAsync(string eventName, string payloadJson)
    {
        if (!IsEnabled || webView?.CoreWebView2 is null) return;
        var encodedEvent = System.Text.Json.JsonSerializer.Serialize(eventName);
        var encodedPayload = string.IsNullOrWhiteSpace(payloadJson) ? "null" : payloadJson;
        await webView.ExecuteScriptAsync($$"""
            (() => {
              window.dispatchEvent(new CustomEvent('leaf-native', { detail: { event: {{encodedEvent}}, payload: {{encodedPayload}}, plugin: '{{manifest.Id}}' } }));
            })()
            """);
        if (!string.IsNullOrWhiteSpace(manifest.Script))
        {
            var scriptPath = Path.Combine(folderPath, manifest.Script);
            if (File.Exists(scriptPath))
                await webView.ExecuteScriptAsync(await File.ReadAllTextAsync(scriptPath));
        }
    }

    public Task StopAsync()
    {
        IsEnabled = false;
        return Task.CompletedTask;
    }
}
