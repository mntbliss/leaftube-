using Microsoft.UI.Xaml.Controls;

namespace leaftube.Core.Playback;

public sealed class WebViewInjectionService
{
    private readonly string injectionsDirectory;
    private readonly Dictionary<string, string> loadedInjections = [];

    public WebViewInjectionService()
    {
        injectionsDirectory = Path.Combine(AppContext.BaseDirectory, "Injections");
    }

    public bool IsVideoSurfaceEnabled { get; set; }
    public bool IsVideoModeWanted { get; set; }

    public async Task InstallAsync(WebView2 webView, bool isVideosInsteadOfPicture)
    {
        IsVideoModeWanted = isVideosInsteadOfPicture;
        var core = webView.CoreWebView2;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("ad-response.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("regular-videos.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("session.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("fullscreen-blocker.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("still-listening.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("player-layout.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("volume-lock.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("ads.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("video-mode.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("playback-events.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("quality.js"));
        await ApplyPlaybackHelpersAsync(webView);
    }

    public async Task ApplyPlaybackHelpersAsync(WebView2 webView)
    {
        await webView.ExecuteScriptAsync(ReadInjection("session.js"));
        await webView.ExecuteScriptAsync(ReadInjection("player-layout.js"));
        await webView.ExecuteScriptAsync(ReadInjection("volume-lock.js"));
        await webView.ExecuteScriptAsync(ReadInjection("ads.js"));
        await webView.ExecuteScriptAsync(ReadInjection("still-listening.js"));
        await webView.ExecuteScriptAsync(ReadInjection("video-mode.js"));
        await SetVideoModeAsync(webView, IsVideoModeWanted);
        if (IsVideoSurfaceEnabled)
        {
            await webView.ExecuteScriptAsync(BuildCssInjector(ReadInjection("hidden-player.css")));
            await webView.ExecuteScriptAsync(ReadInjection("video-surface.js"));
            await webView.ExecuteScriptAsync("typeof window.__leafPinVideoSurface === 'function' && window.__leafPinVideoSurface()");
        }
        else
        {
            await webView.ExecuteScriptAsync("typeof window.__leafClearVideoSurface === 'function' && window.__leafClearVideoSurface()");
            await webView.ExecuteScriptAsync("(() => { const style = document.getElementById('leaf-hidden-player-style'); if (style) style.remove(); })()");
        }
    }

    public async Task TintVideoAsync(WebView2 webView, string cssColor, bool isTinted, int durationMs) =>
        await webView.ExecuteScriptAsync("typeof window.__leafTintVideo === 'function' && window.__leafTintVideo("
            + $"'{cssColor}', {(isTinted ? "true" : "false")}, {durationMs})");

    public async Task SetVideoModeAsync(WebView2 webView, bool wantVideo)
    {
        IsVideoModeWanted = wantVideo;
        var literal = wantVideo ? "true" : "false";
        await webView.ExecuteScriptAsync($"typeof window.__leafSetVideoMode === 'function' && window.__leafSetVideoMode({literal})");
    }

    public string ReadInjection(string fileName)
    {
        if (loadedInjections.TryGetValue(fileName, out var loaded)) return loaded;
        var path = Path.Combine(injectionsDirectory, fileName);
        return loadedInjections[fileName] = File.Exists(path) ? File.ReadAllText(path) : "";
    }

    private static string BuildCssInjector(string cssText)
    {
        var encodedCss = System.Text.Json.JsonSerializer.Serialize(cssText);
        return $$"""
            (() => {
              const cssText = {{encodedCss}};
              let styleElement = document.getElementById('leaf-hidden-player-style');
              if (!styleElement) {
                styleElement = document.createElement('style');
                styleElement.id = 'leaf-hidden-player-style';
                (document.head || document.documentElement).appendChild(styleElement);
              }
              if (styleElement.textContent !== cssText) styleElement.textContent = cssText;
            })();
            """;
    }
}
