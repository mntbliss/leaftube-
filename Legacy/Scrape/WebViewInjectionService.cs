using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace leaftube.Legacy.Scrape;

public sealed class WebViewInjectionService
{
    private readonly string injectionsDirectory;

    public WebViewInjectionService()
    {
        injectionsDirectory = Path.Combine(AppContext.BaseDirectory, "Injections");
    }

    public bool IsDarkTheme { get; set; }
    public bool IsVideoSurfaceEnabled { get; set; }
    public bool IsVideoModeWanted { get; set; }

    public async Task InstallAsync(WebView2 webView, bool isVideosInsteadOfPicture)
    {
        IsVideoModeWanted = isVideosInsteadOfPicture;
        var core = webView.CoreWebView2;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("ad-response.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("session.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("fullscreen-blocker.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("still-listening.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("queue-thumbnails.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("player-layout.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("volume-lock.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("ads.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("video-mode.js"));
        await ApplyPlaybackHelpersAsync(webView);
    }

    public async Task InstallYoutubePlayerAsync(WebView2 webView)
    {
        var core = webView.CoreWebView2 ?? throw new InvalidOperationException("YouTube player failed to start.");
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("youtube-player.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("volume-lock.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("ads.js"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadInjection("fullscreen-blocker.js"));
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

    public async Task SetVideoModeAsync(WebView2 webView, bool wantVideo)
    {
        IsVideoModeWanted = wantVideo;
        var literal = wantVideo ? "true" : "false";
        await webView.ExecuteScriptAsync($"typeof window.__leafSetVideoMode === 'function' && window.__leafSetVideoMode({literal})");
    }

    public async Task ApplyLiveCssAsync(WebView2 webView) => await ApplyPlaybackHelpersAsync(webView);

    public async Task<bool> IsThemeReadyAsync(WebView2 webView)
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync("!!document.querySelector('ytmusic-app')");
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public string ReadInjection(string fileName)
    {
        var path = Path.Combine(injectionsDirectory, fileName);
        return File.Exists(path) ? File.ReadAllText(path) : "";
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
