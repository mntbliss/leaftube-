using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using leaftube.Helpers;
using leaftube.Models;

namespace leaftube.Services;

public sealed class YoutubePlayerService
{
    private readonly WebView2 webView;
    private double lastVolumeLevel = 0.5;
    private bool lastMuted;
    private bool hasAppliedStartupVolume;

    public YoutubePlayerService(WebView2 webView)
    {
        this.webView = webView;
    }

    public double LastVolumeLevel => lastVolumeLevel;
    public bool LastMuted => lastMuted;

    public void RememberVolume(double volumeLevel, bool isMuted)
    {
        lastVolumeLevel = Math.Clamp(volumeLevel, 0, 1);
        lastMuted = isMuted;
    }

    public async Task<NowPlaying?> ReadNowPlayingAsync()
    {
        const string script = """
            (() => {
              const playerBar = document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar');
              const api = (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
              let videoData = null;
              try { videoData = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null; } catch {}
              const titleElement = playerBar && playerBar.querySelector('.title');
              const bylineElement = playerBar && playerBar.querySelector('.byline');
              const shadowRoot = playerBar && playerBar.shadowRoot;
              const thumbnailElement = (playerBar && playerBar.querySelector('img')) || (shadowRoot && shadowRoot.querySelector('img'));
              const thumbnailShadow = (playerBar && playerBar.querySelector('yt-img-shadow')) || (shadowRoot && shadowRoot.querySelector('yt-img-shadow'));
              const apiTitle = (videoData && videoData.title) || '';
              const apiAuthor = (videoData && videoData.author) || '';
              const barTitle = (titleElement && titleElement.textContent.trim()) || '';
              const barByline = (bylineElement && bylineElement.textContent.trim()) || '';
              const titleText = apiTitle || barTitle;
              const bylineText = apiAuthor || barByline;
              let videoId = (videoData && videoData.video_id) || (playerBar && (playerBar.getAttribute('video-id') || playerBar.videoId)) || '';
              if (!videoId) {
                try { videoId = new URL(location.href).searchParams.get('v') || ''; } catch {}
              }
              let thumbnailUrl = '';
              if (thumbnailElement) {
                thumbnailUrl = thumbnailElement.currentSrc || thumbnailElement.src || thumbnailElement.getAttribute('src') || thumbnailElement.getAttribute('data-src') || '';
              }
              if ((!thumbnailUrl || thumbnailUrl.startsWith('data:') || thumbnailUrl.startsWith('blob:')) && thumbnailShadow) {
                thumbnailUrl = thumbnailShadow.getAttribute('src') || thumbnailShadow.src || '';
              }
              if (thumbnailUrl.startsWith('//')) thumbnailUrl = 'https:' + thumbnailUrl;
              if (videoId) {
                thumbnailUrl = 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg';
              } else if (thumbnailUrl.includes('i.ytimg.com')) {
                thumbnailUrl = thumbnailUrl.replace(/=w\d+-h\d+-/, '=w512-h512-').replace(/=w\d+-h\d+/, '=w512-h512');
              }
              const videoElement = document.querySelector('#movie_player video.html5-main-video, #movie_player video, video.html5-main-video, video');
              const avToggle = document.querySelector('ytmusic-av-toggle');
              const playerPage = document.querySelector('ytmusic-player-page');
              const videoModeSelected = !!(
                (playerPage && playerPage.videoMode)
                || (playerBar && playerBar.isVideo)
                || (playerPage && playerPage.hasAttribute('video-mode'))
                || document.body.classList.contains('video-mode')
                || (avToggle && avToggle.getAttribute('is-video-playback-mode-selected') === 'true')
              );
              const hasVideoFrames = !!(videoElement && videoElement.videoWidth > 0 && videoElement.videoHeight > 0);
              const isVideo = !!(videoModeSelected || hasVideoFrames);
              const mediaElements = Array.from(document.querySelectorAll('#movie_player video, video.html5-main-video, video, audio'));
              const mediaElement = mediaElements.find((element) => !element.paused) || mediaElements[0] || null;
              let positionSeconds = 0, durationSeconds = 0, progressPercent = 0, isPaused = true;
              if (mediaElement && typeof mediaElement.currentTime === 'number' && typeof mediaElement.duration === 'number') {
                positionSeconds = mediaElement.currentTime || 0;
                durationSeconds = mediaElement.duration || 0;
                if (durationSeconds > 0) progressPercent = Math.max(0, Math.min(100, (positionSeconds / durationSeconds) * 100));
                isPaused = Boolean(mediaElement.paused);
              }
              const likeButton = playerBar && (playerBar.querySelector('#button-shape-like button, [aria-label*="like" i]'));
              const isLiked = !!(likeButton && (likeButton.getAttribute('aria-pressed') === 'true' || likeButton.getAttribute('aria-checked') === 'true'));
              return {
                title: titleText,
                channel: bylineText,
                thumbnailUrl,
                videoId,
                isVideo,
                positionSeconds,
                durationSeconds,
                progressPercent,
                isPaused,
                volumeLevel: mediaElement && typeof mediaElement.volume === 'number' ? mediaElement.volume : 0,
                isMuted: mediaElement ? Boolean(mediaElement.muted) : false,
                isLiked,
                watchUrl: location.href
              };
            })()
            """;

        var nowPlaying = await ExecuteJsonAsync<NowPlaying>(script);
        if (nowPlaying is null) return null;
        nowPlaying.ThumbnailUrl = DiscordActivityHelper.UpgradeThumbnailUrl(nowPlaying.ThumbnailUrl);
        nowPlaying.RepeatMode = await ReadRepeatModeAsync() ?? "NO_REPEAT";

        if (!hasAppliedStartupVolume)
        {
            hasAppliedStartupVolume = true;
            await SetVolumeAsync(lastVolumeLevel);
            await SetMutedAsync(lastMuted);
        }
        return nowPlaying;
    }

    public async Task PlayPauseAsync()
    {
        const string script = """
            (() => {
              const mediaElements = Array.from(document.querySelectorAll('#movie_player video, video.html5-main-video, video, audio'));
              const mediaElement = mediaElements.find((element) => !element.paused) || mediaElements[0] || null;
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const playerApi = (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
              const playButton = playerBar && (playerBar.querySelector('#play-pause-button, .play-pause-button'));
              const playerState = playerApi && typeof playerApi.getPlayerState === 'function' ? playerApi.getPlayerState() : -1;
              const paused = playerState === 1 ? false : (mediaElement ? mediaElement.paused : true);
              if (!paused) {
                window.__leafUserPaused = true;
                if (playerApi && typeof playerApi.pauseVideo === 'function') playerApi.pauseVideo();
                if (mediaElement) mediaElement.pause();
                return;
              }
              window.__leafUserPaused = false;
              if (playerApi && typeof playerApi.playVideo === 'function') playerApi.playVideo();
              if (mediaElement) {
                const playAttempt = mediaElement.play();
                if (playAttempt && typeof playAttempt.catch === 'function') {
                  playAttempt.catch(() => { if (playButton) playButton.click(); });
                }
                return;
              }
              if (playButton) playButton.click();
            })()
            """;
        await webView.ExecuteScriptAsync(script);
    }

    public async Task NextAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const nextButton = playerBar && (playerBar.querySelector('.next-button') || (playerBar.shadowRoot && playerBar.shadowRoot.querySelector('.next-button')));
              if (nextButton) nextButton.click();
            })()
            """);
    }

    public async Task PreviousAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              if (mediaElement && mediaElement.currentTime > 3) { mediaElement.currentTime = 0; return; }
              const previousButton = playerBar && (playerBar.querySelector('.previous-button') || (playerBar.shadowRoot && playerBar.shadowRoot.querySelector('.previous-button')));
              if (previousButton) previousButton.click();
            })()
            """);
    }

    public async Task SeekToFractionAsync(double fraction)
    {
        var safeFraction = Math.Clamp(fraction, 0, 1);
        await webView.ExecuteScriptAsync($$"""
            (() => {
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              if (!mediaElement || !mediaElement.duration) return;
              mediaElement.currentTime = {{safeFraction.ToString(System.Globalization.CultureInfo.InvariantCulture)}} * mediaElement.duration;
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
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              if (mediaElement) mediaElement.volume = fraction;
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const playerApi = playerBar && playerBar.playerApi_;
              if (playerApi && typeof playerApi.setVolume === 'function') {
                playerApi.setVolume(Math.round(fraction * 100));
              }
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
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              if (mediaElement) mediaElement.muted = {{mutedLiteral}};
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              if (playerBar && playerBar.playerApi_ && typeof playerBar.playerApi_.setMuted === 'function') {
                playerBar.playerApi_.setMuted({{mutedLiteral}});
              }
              if (typeof window.__leafSetVolumeLock === 'function') window.__leafSetVolumeLock(window.__leafLockedVolume, {{mutedLiteral}});
            })()
            """);
    }

    public async Task ClickLikeAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              if (!playerBar) return;
              const likeShape = playerBar.querySelector('#button-shape-like') || (playerBar.shadowRoot && playerBar.shadowRoot.querySelector('#button-shape-like'));
              const likeButton = likeShape && ((likeShape.shadowRoot && likeShape.shadowRoot.querySelector('button')) || likeShape.querySelector('button'));
              if (likeButton) likeButton.click();
            })()
            """);
    }

    public async Task ClickRepeatAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              if (!playerBar) return;
              const root = playerBar.shadowRoot || playerBar;
              const repeatControl = root.querySelector('yt-icon-button.repeat, yt-icon-button[class*="repeat"], .repeat');
              const button = repeatControl && repeatControl.querySelector('button');
              if (button) button.click();
            })()
            """);
    }

    public async Task KeepAliveAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              try { window._lact = Date.now(); } catch {}
              const prompts = document.querySelectorAll('ytmusic-you-there-renderer, yt-confirm-dialog-renderer');
              prompts.forEach((prompt) => {
                const buttons = prompt.querySelectorAll('tp-yt-paper-button, yt-button-renderer button, button');
                if (buttons.length) buttons[buttons.length - 1].click();
              });
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              const stillListening = document.querySelector('ytmusic-you-there-renderer');
              const kidsToast = document.querySelector('ytmusic-popup-container tp-yt-paper-toast, ytmusic-toast-renderer, yt-notification-action-renderer');
              if (kidsToast) {
                const resume = kidsToast.querySelector('button, tp-yt-paper-button, yt-button-renderer');
                if (resume) resume.click();
              }
              if (mediaElement && mediaElement.paused && !window.__leafUserPaused && (stillListening || window.__leafResumeAfterPrompt)) {
                window.__leafResumeAfterPrompt = false;
                mediaElement.play().catch(() => {});
              }
            })()
            """);
    }

    public async Task<string> NavigateInsideAsync(string url)
    {
        var encodedUrl = JsonSerializer.Serialize(url);
        try
        {
            var raw = await webView.ExecuteScriptAsync($$"""
                (() => {
                  if (typeof window.__leafNavigate === 'function') return window.__leafNavigate({{encodedUrl}});
                  if (typeof window.__leafOpenHomeCard === 'function') return window.__leafOpenHomeCard({{encodedUrl}});
                  return 'missing';
                })()
                """);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return "missing";
            return JsonSerializer.Deserialize<string>(raw) ?? "missing";
        }
        catch
        {
            return "error";
        }
    }

    public async Task<bool> IsPlayerPageOpenAsync()
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync("typeof window.__leafPlayerPageOpen === 'function' ? window.__leafPlayerPageOpen() : false");
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public async Task ClosePlayerPageAsync()
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            await webView.ExecuteScriptAsync("typeof window.__leafClosePlayerPage === 'function' && window.__leafClosePlayerPage()");
            if (!await IsPlayerPageOpenAsync()) return;
            await Task.Delay(80);
        }
    }

    public async Task OpenPlayerPageAsync()
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            await webView.ExecuteScriptAsync("typeof window.__leafOpenPlayerPage === 'function' && window.__leafOpenPlayerPage()");
            if (await IsPlayerPageOpenAsync()) return;
            await Task.Delay(120);
        }
    }

    public async Task EnsurePlaybackAsync()
    {
        await webView.ExecuteScriptAsync("""
            (() => {
              window.__leafUserPaused = false;
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const playerApi = (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
              const playerState = playerApi && typeof playerApi.getPlayerState === 'function' ? playerApi.getPlayerState() : -1;
              if (playerState === 1) {
                if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume();
                return;
              }
              if (playerApi && typeof playerApi.playVideo === 'function') playerApi.playVideo();
              const mediaElement = document.querySelector('#movie_player video, video.html5-main-video, video') || document.querySelector('audio');
              if (mediaElement && mediaElement.paused) mediaElement.play().catch(() => {});
              if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume();
            })()
            """);
    }

    public async Task<bool> HasVisiblePageContentAsync(string? expectedUrl = null)
    {
        try
        {
            var encodedExpectedUrl = JsonSerializer.Serialize(expectedUrl ?? "");
            var script = "typeof window.__leafPageHasContent === 'function' ? window.__leafPageHasContent(" + encodedExpectedUrl + " || undefined) : true";
            var raw = await webView.ExecuteScriptAsync(script);
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public async Task<string> ReadCurrentVideoIdAsync()
    {
        const string script = """
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              const api = (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
              try {
                const data = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null;
                if (data && data.video_id) return data.video_id;
              } catch {}
              const fromBar = playerBar && (playerBar.getAttribute('video-id') || playerBar.videoId);
              if (fromBar) return fromBar;
              try {
                return new URL(location.href).searchParams.get('v') || '';
              } catch {}
              return '';
            })()
            """;
        try
        {
            var raw = await webView.ExecuteScriptAsync(script);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return "";
            return JsonSerializer.Deserialize<string>(raw) ?? "";
        }
        catch
        {
            return "";
        }
    }

    public async Task<string> ReadCurrentUrlAsync()
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync("location.href");
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return webView.CoreWebView2?.Source ?? "";
            return JsonSerializer.Deserialize<string>(raw) ?? webView.CoreWebView2?.Source ?? "";
        }
        catch
        {
            return webView.CoreWebView2?.Source ?? "";
        }
    }

    public async Task<string?> ReadAccountAvatarAsync()
    {
        const string script = """
            (() => {
              const selectors = [
                'ytmusic-settings-button img',
                'ytmusic-nav-bar img',
                '#avatar-btn img',
                'button[aria-label*="Account" i] img',
                'ytmusic-settings-button yt-img-shadow img',
                '#avatar img'
              ];
              for (const selector of selectors) {
                const image = document.querySelector(selector);
                const url = image && (image.currentSrc || image.src || image.getAttribute('src') || '');
                if (url && !url.startsWith('data:')) return url;
              }
              const cfg = window.ytcfg && (window.ytcfg.data_ || window.ytcfg.get && window.ytcfg.get('DATASYNC_ID'));
              const avatar = window.ytcfg && window.ytcfg.data_ && (window.ytcfg.data_.ACCOUNT_PHOTO || window.ytcfg.data_.USER_AVATAR || window.ytcfg.data_.LOGGED_IN_USER_AVATAR);
              return typeof avatar === 'string' ? avatar : '';
            })()
            """;
        try
        {
            var raw = await webView.ExecuteScriptAsync(script);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return null;
            return JsonSerializer.Deserialize<string>(raw);
        }
        catch
        {
            return null;
        }
    }

    public async Task SeekToSecondsAsync(int seconds)
    {
        await webView.ExecuteScriptAsync($$"""
            (() => {
              const mediaElement = document.querySelector('video') || document.querySelector('audio');
              if (mediaElement) mediaElement.currentTime = {{seconds}};
            })()
            """);
    }

    private async Task<string?> ReadRepeatModeAsync()
    {
        const string script = """
            (() => {
              const playerBar = (document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar'));
              if (!playerBar) return 'NO_REPEAT';
              const root = playerBar.shadowRoot || playerBar;
              const repeatControl = root.querySelector('yt-icon-button.repeat, yt-icon-button[class*="repeat"], .repeat');
              if (!repeatControl) return 'NO_REPEAT';
              const text = ((repeatControl.innerHTML || '') + ' ' + (repeatControl.getAttribute('aria-label') || '') + ' ' + (repeatControl.className || '')).toLowerCase();
              if (text.includes('repeat-one') || text.includes('repeat_one') || text.includes('one')) return 'REPEAT_ONE';
              if (text.includes('repeat-all') || text.includes('repeat_all')) return 'REPEAT_ALL';
              return 'NO_REPEAT';
            })()
            """;
        return await ExecuteJsonAsync<string>(script);
    }

    private async Task<T?> ExecuteJsonAsync<T>(string script)
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync(script);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return default;
            return JsonSerializer.Deserialize<T>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            return default;
        }
    }
}
