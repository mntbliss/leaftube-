using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using leaftube.Helpers;
using leaftube.Models;

namespace leaftube.Services;

internal sealed class YoutubeChannelVideoService
{
    private readonly WebView2 webView;
    private bool isReady;

    public YoutubeChannelVideoService(WebView2 webView)
    {
        this.webView = webView;
    }

    public bool IsReady => isReady && webView.CoreWebView2 is not null;

    public async Task EnsureReadyAsync(CoreWebView2Environment environment)
    {
        if (isReady && webView.CoreWebView2 is not null) return;
        await leaftube.App.WebViewSession.PrepareAsync(webView, environment, enableContextMenus: false, YoutubeUrlHelper.IsAllowedBrowseUrl);
        isReady = true;
    }

    public async Task<List<HomeCard>> LoadVideosAsync(string channelId)
    {
        if (webView.CoreWebView2 is null || string.IsNullOrWhiteSpace(channelId))
            return [];

        var url = "https://www.youtube.com/channel/" + channelId + "/videos";
        var loaded = new TaskCompletionSource<bool>();
        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args) => loaded.TrySetResult(args.IsSuccess);
        webView.CoreWebView2.NavigationCompleted += OnCompleted;
        try
        {
            webView.CoreWebView2.Navigate(url);
            await Task.WhenAny(loaded.Task, Task.Delay(8000));
        }
        finally
        {
            webView.CoreWebView2.NavigationCompleted -= OnCompleted;
        }

        for (var attempt = 0; attempt < 16; attempt++)
        {
            await webView.ExecuteScriptAsync("""
                (() => {
                  const accept = document.querySelector('button[aria-label*="Accept" i], button[aria-label*="Agree" i], form[action*="consent"] button');
                  if (accept) accept.click();
                  window.scrollTo(0, Math.min(document.body.scrollHeight, 1800));
                })()
                """);
            var cards = await ScrapeAsync(channelId);
            if (cards.Count > 0 && cards.All(card => CatalogTitleHelper.HasRealTitle(card.Title)))
                return cards;
            await Task.Delay(attempt == 0 ? 220 : 180);
        }

        return await ScrapeAsync(channelId);
    }

    private async Task<List<HomeCard>> ScrapeAsync(string channelId)
    {
        var cards = await WebViewJson.ExecuteAsync<List<HomeCard>>(webView, """
            (() => {
              const cards = [];
              const seen = new Set();
              const textOf = (value) => {
                if (!value) return '';
                if (typeof value === 'string') return value.replace(/\s+/g, ' ').trim();
                if (value.simpleText) return String(value.simpleText).replace(/\s+/g, ' ').trim();
                if (value.content) return String(value.content).replace(/\s+/g, ' ').trim();
                if (Array.isArray(value.runs)) return value.runs.map((run) => run && run.text ? run.text : '').join('').replace(/\s+/g, ' ').trim();
                return '';
              };
              const thumbOf = (value) => {
                const sources = value?.thumbnailViewModel?.image?.sources
                  || value?.image?.sources
                  || value?.thumbnail?.thumbnails
                  || [];
                if (Array.isArray(sources) && sources.length) return sources[sources.length - 1].url || '';
                return '';
              };
              const pushVideo = (videoId, title, subtitle, thumbnailUrl) => {
                if (!videoId || seen.has(videoId)) return;
                if (!title || (title.length === 11 && /^[a-zA-Z0-9_-]+$/.test(title))) return;
                seen.add(videoId);
                cards.push({
                  title,
                  subtitle: subtitle || '',
                  thumbnailUrl: thumbnailUrl || ('https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg'),
                  href: 'https://www.youtube.com/watch?v=' + videoId,
                  channelHref: 'https://music.youtube.com/browse/' + CHANNEL_ID,
                  mediaKind: 'video',
                  videoId
                });
              };
              const readLockup = (lockup) => {
                if (!lockup) return;
                const videoId = lockup.contentId
                  || lockup.rendererContext?.commandContext?.onTap?.innertubeCommand?.watchEndpoint?.videoId
                  || '';
                const title = textOf(lockup.metadata?.lockupMetadataViewModel?.title)
                  || textOf(lockup.metadata?.lockupMetadataViewModel?.title?.content);
                const subtitle = textOf(lockup.metadata?.lockupMetadataViewModel?.metadata?.contentMetadataViewModel?.metadataRows?.[0]?.metadataParts?.[0]?.text);
                pushVideo(videoId, title, subtitle, thumbOf(lockup.contentImage));
              };
              const walk = (node) => {
                if (!node || typeof node !== 'object') return;
                if (node.lockupViewModel) readLockup(node.lockupViewModel);
                const video = node.videoRenderer || node.gridVideoRenderer || node.richItemRenderer?.content?.videoRenderer;
                if (video && video.videoId) {
                  const thumbs = video.thumbnail && Array.isArray(video.thumbnail.thumbnails) ? video.thumbnail.thumbnails : [];
                  const thumb = thumbs.length ? thumbs[thumbs.length - 1].url : '';
                  pushVideo(video.videoId, textOf(video.title) || textOf(video.headline), textOf(video.ownerText) || textOf(video.shortBylineText) || textOf(video.publishedTimeText), thumb);
                }
                if (Array.isArray(node)) node.forEach(walk);
                else Object.keys(node).forEach((key) => walk(node[key]));
              };
              try { walk(window.ytInitialData); } catch {}
              document.querySelectorAll('ytd-rich-item-renderer, ytd-grid-video-renderer, ytd-video-renderer, yt-lockup-view-model, ytd-rich-grid-media').forEach((node) => {
                const link = node.querySelector('a#video-title-link, a#video-title, a#thumbnail[href*="watch"], a[href*="watch?v="]');
                if (!link || !link.href) return;
                let videoId = '';
                try { videoId = new URL(link.href, location.href).searchParams.get('v') || ''; } catch {}
                const titleNode = node.querySelector('#video-title, yt-formatted-string#video-title, a#video-title-link, h3, .yt-lockup-metadata-view-model-wiz__title');
                const title = ((titleNode && (titleNode.getAttribute('title') || titleNode.getAttribute('aria-label') || titleNode.textContent)) || link.getAttribute('title') || link.getAttribute('aria-label') || '').replace(/\s+/g, ' ').trim();
                const img = node.querySelector('img');
                const thumbnailUrl = img ? (img.currentSrc || img.src || img.getAttribute('src') || '') : '';
                const byline = node.querySelector('#channel-name, ytd-channel-name, #metadata-line');
                pushVideo(videoId, title, byline ? byline.textContent.replace(/\s+/g, ' ').trim() : '', thumbnailUrl.startsWith('//') ? 'https:' + thumbnailUrl : thumbnailUrl);
              });
              return cards;
            })()
            """.Replace("CHANNEL_ID", "\"" + JsonEscape(channelId) + "\"")) ?? [];

        foreach (var card in cards)
        {
            card.Href = YoutubeUrlHelper.CanonicalizeHref(card.Href);
            card.ChannelHref = YoutubeUrlHelper.ChannelHrefFromId(channelId);
            card.ThumbnailUrl = ThumbnailHelper.KeepOriginal(card.ThumbnailUrl);
            card.MediaKind = "video";
        }
        return cards.Where(card => CatalogTitleHelper.HasRealTitle(card.Title)).ToList();
    }

    private static string JsonEscape(string value) =>
        System.Text.Json.JsonSerializer.Serialize(value).Trim('"');
}
