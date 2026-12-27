using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using leaftube.Helpers;
using leaftube.Models;

namespace leaftube.Services;

internal sealed class YoutubeWatchPlayerService
{
    private readonly WebView2 webView;
    private readonly WebViewInjectionService injectionService;
    private double lastVolumeLevel = 0.5;
    private bool lastMuted;
    private bool isReady;

    public YoutubeWatchPlayerService(WebView2 webView, WebViewInjectionService injectionService)
    {
        this.webView = webView;
        this.injectionService = injectionService;
    }

    public WebView2 View => webView;
    public double LastVolumeLevel => lastVolumeLevel;
    public bool LastMuted => lastMuted;
    public bool IsReady => isReady && webView.CoreWebView2 is not null;
    public DateTime LastActiveUtc { get; private set; } = DateTime.UtcNow;

    public void RememberVolume(double volumeLevel, bool isMuted)
    {
        lastVolumeLevel = Math.Clamp(volumeLevel, 0, 1);
        lastMuted = isMuted;
    }

    public void MarkActive() => LastActiveUtc = DateTime.UtcNow;

    public async Task EnsureReadyAsync(CoreWebView2Environment environment)
    {
        if (IsReady) return;
        await leaftube.App.WebViewSession.PrepareAsync(webView, environment, enableContextMenus: false, YoutubeUrlHelper.IsAllowedBrowseUrl);
        await injectionService.InstallYoutubePlayerAsync(webView);
        isReady = true;
    }

    public async Task PlayAsync(string href)
    {
        if (webView.CoreWebView2 is null) return;
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        if (string.IsNullOrWhiteSpace(videoId)) return;
        MarkActive();
        var watchUrl = "https://www.youtube.com/watch?v=" + videoId;
        var current = await ReadCurrentUrlAsync();
        if (!YoutubeUrlHelper.UrlMatchesRequest(current, watchUrl))
        {
            var loaded = new TaskCompletionSource<bool>();
            void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args) => loaded.TrySetResult(args.IsSuccess);
            webView.CoreWebView2.NavigationCompleted += OnCompleted;
            try
            {
                webView.CoreWebView2.Navigate(watchUrl);
                await Task.WhenAny(loaded.Task, Task.Delay(8000));
            }
            finally
            {
                webView.CoreWebView2.NavigationCompleted -= OnCompleted;
            }
        }

        await webView.ExecuteScriptAsync(injectionService.ReadInjection("youtube-player.js"));
        await webView.ExecuteScriptAsync("typeof window.__leafYoutubePlay === 'function' && window.__leafYoutubePlay(" + WebViewJson.Encode(videoId) + ")");
        await SetVolumeAsync(lastVolumeLevel);
        await SetMutedAsync(lastMuted);
        for (var attempt = 0; attempt < 24; attempt++)
        {
            var currentId = await ReadCurrentVideoIdAsync();
            if (string.Equals(currentId, videoId, StringComparison.OrdinalIgnoreCase))
                break;
            await Task.Delay(120);
        }
    }

    public async Task<NowPlaying?> ReadNowPlayingAsync()
    {
        if (!IsReady) return null;
        await webView.ExecuteScriptAsync(injectionService.ReadInjection("youtube-player.js"));
        var nowPlaying = await WebViewJson.ExecuteAsync<NowPlaying>(webView, "typeof window.__leafYoutubeNowPlaying === 'function' ? window.__leafYoutubeNowPlaying() : null");
        if (nowPlaying is null) return null;
        nowPlaying.ThumbnailUrl = ThumbnailHelper.Resolve(nowPlaying.ThumbnailUrl, nowPlaying.VideoId);
        nowPlaying.IsVideo = true;
        if (!string.IsNullOrWhiteSpace(nowPlaying.VideoId))
            nowPlaying.WatchUrl = "https://www.youtube.com/watch?v=" + nowPlaying.VideoId;
        return nowPlaying;
    }

    public async Task<(int Width, int Height)> ReadVideoSizeAsync()
    {
        var size = await WebViewJson.ExecuteAsync<VideoSize>(webView, "typeof window.__leafYoutubeVideoSize === 'function' ? window.__leafYoutubeVideoSize() : { width: 0, height: 0 }");
        return (size?.Width ?? 0, size?.Height ?? 0);
    }

    public Task PlayPauseAsync() => webView.ExecuteScriptAsync("typeof window.__leafYoutubePlayPause === 'function' && window.__leafYoutubePlayPause()").AsTask();

    public Task PauseAsync() => webView.ExecuteScriptAsync("typeof window.__leafYoutubePause === 'function' && window.__leafYoutubePause()").AsTask();

    public Task NextAsync() => webView.ExecuteScriptAsync("typeof window.__leafYoutubeNext === 'function' && window.__leafYoutubeNext()").AsTask();

    public Task PreviousAsync() => webView.ExecuteScriptAsync("typeof window.__leafYoutubePrevious === 'function' && window.__leafYoutubePrevious()").AsTask();

    public Task ClickLikeAsync() => webView.ExecuteScriptAsync("typeof window.__leafYoutubeLike === 'function' && window.__leafYoutubeLike()").AsTask();

    public async Task SeekToFractionAsync(double fraction)
    {
        var safeFraction = Math.Clamp(fraction, 0, 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await webView.ExecuteScriptAsync($$"""
            (() => {
              const mediaElement = document.querySelector('#movie_player video, video');
              if (!mediaElement || !mediaElement.duration) return;
              mediaElement.currentTime = {{safeFraction}} * mediaElement.duration;
            })()
            """);
    }

    public async Task SetVolumeAsync(double fraction)
    {
        lastVolumeLevel = Math.Clamp(fraction, 0, 1);
        var invariantVolume = lastVolumeLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await webView.ExecuteScriptAsync($$"""
            (() => {
              const fraction = {{invariantVolume}};
              const mediaElement = document.querySelector('#movie_player video, video');
              if (mediaElement) mediaElement.volume = fraction;
              const playerApi = document.getElementById('movie_player');
              if (playerApi && typeof playerApi.setVolume === 'function') playerApi.setVolume(Math.round(fraction * 100));
              if (typeof window.__leafSetVolumeLock === 'function') window.__leafSetVolumeLock(fraction, window.__leafLockedMuted);
            })()
            """);
    }

    public async Task SetMutedAsync(bool isMuted)
    {
        lastMuted = isMuted;
        var mutedLiteral = isMuted ? "true" : "false";
        await webView.ExecuteScriptAsync($$"""
            (() => {
              const mediaElement = document.querySelector('#movie_player video, video');
              if (mediaElement) mediaElement.muted = {{mutedLiteral}};
              const playerApi = document.getElementById('movie_player');
              if (playerApi && typeof playerApi.setMuted === 'function') playerApi.setMuted({{mutedLiteral}});
              if (typeof window.__leafSetVolumeLock === 'function') window.__leafSetVolumeLock(window.__leafLockedVolume, {{mutedLiteral}});
            })()
            """);
    }

    public async Task<string> ReadCurrentVideoIdAsync()
    {
        var nowPlaying = await ReadNowPlayingAsync();
        return nowPlaying?.VideoId ?? "";
    }

    public async Task<string> ReadCurrentUrlAsync()
    {
        if (webView.CoreWebView2 is null) return "";
        var href = await WebViewJson.ExecuteStringAsync(webView, "location.href");
        return string.IsNullOrWhiteSpace(href) ? webView.CoreWebView2.Source ?? "" : href;
    }

    public async Task UnloadAsync()
    {
        if (webView.CoreWebView2 is null) return;
        try
        {
            await PauseAsync();
            webView.CoreWebView2.Navigate("about:blank");
        }
        catch
        {
        }
    }

    private sealed class VideoSize
    {
        public int Width { get; set; }
        public int Height { get; set; }
    }
}
