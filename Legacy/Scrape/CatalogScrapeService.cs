using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

using leaftube.Models;

namespace leaftube.Legacy.Scrape;

internal sealed class CatalogScrapeService
{
    private readonly JsonSerializerOptions jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<CatalogPage> ScrapeAsync(WebView2 webView, string url)
    {
        var page = await WebViewJson.ExecuteAsync<CatalogPage>(webView, BuildPageScript()) ?? new CatalogPage();
        if (string.IsNullOrWhiteSpace(page.Href))
            page.Href = url;
        page.Href = YoutubeUrlHelper.CanonicalizeHref(page.Href);
        if (YoutubeUrlHelper.UrlMatchesRequest(page.Href, url) || string.IsNullOrWhiteSpace(page.Kind))
            page.Kind = YoutubeUrlHelper.SectionForUrl(string.IsNullOrWhiteSpace(page.Href) ? url : page.Href);
        UpgradePage(page);
        CatalogDedupe.Apply(page);
        return page;
    }

    public async Task<bool> ClickPageActionAsync(WebView2 webView, string action)
    {
        var encoded = JsonSerializer.Serialize(action);
        var raw = await webView.ExecuteScriptAsync($$"""
            (() => {
              const action = {{encoded}};
              const clickMatch = (selectors) => {
                for (const selector of selectors) {
                  const node = document.querySelector(selector);
                  if (!node) continue;
                  const button = node.matches('button') ? node : (node.querySelector('button') || node);
                  button.click();
                  return true;
                }
                return false;
              };
              if (action === 'save') return clickMatch(['button[aria-label*="Save" i]', '[aria-label*="Save to library" i]', 'ytmusic-toggle-button-renderer[aria-label*="Save" i]']);
              if (action === 'like') return clickMatch(['ytmusic-responsive-header-renderer button[aria-label*="Like" i]', 'ytmusic-detail-header-renderer button[aria-label*="Like" i]', 'button[aria-label="Like"]']);
              if (action === 'subscribe') return clickMatch(['button[aria-label*="Subscribe" i]', 'ytmusic-subscribe-button-renderer button', '#subscribe-button button']);
              return false;
            })()
            """);
        return string.Equals(raw?.Trim('"'), "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> MovePlaylistItemAsync(WebView2 webView, int fromIndex, int toIndex)
    {
        var raw = await webView.ExecuteScriptAsync($$"""
            (async () => {
              const fromIndex = {{fromIndex}};
              const toIndex = {{toIndex}};
              const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
              const shelf = document.querySelector('ytmusic-playlist-shelf-renderer, ytmusic-shelf-renderer');
              if (!shelf) return false;
              const items = () => Array.from(shelf.querySelectorAll('ytmusic-responsive-list-item-renderer'));
              const list = items();
              const fromItem = list[fromIndex];
              const toItem = list[toIndex];
              if (!fromItem || !toItem) return false;

              try {
                const dataTransfer = new DataTransfer();
                fromItem.dispatchEvent(new DragEvent('dragstart', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('dragenter', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, dataTransfer }));
                fromItem.dispatchEvent(new DragEvent('dragend', { bubbles: true, cancelable: true, dataTransfer }));
                await sleep(180);
              } catch {}

              const moved = items();
              if (moved[toIndex] === fromItem || moved.indexOf(fromItem) === toIndex) return true;

              const step = toIndex > fromIndex ? 1 : -1;
              const label = step > 0 ? 'move down' : 'move up';
              for (let index = fromIndex; index !== toIndex; index += step) {
                const currentItems = items();
                const item = currentItems[index];
                if (!item) return false;
                const menuButton = item.querySelector('ytmusic-menu-renderer button, button[aria-label*="Action" i], button[aria-label*="menu" i]');
                if (!menuButton) return false;
                menuButton.click();
                await sleep(160);
                const entry = Array.from(document.querySelectorAll('ytmusic-menu-popup-renderer ytmusic-menu-navigation-item-renderer, ytmusic-menu-service-item-renderer, tp-yt-paper-item, yt-list-item-view-model'))
                  .find((node) => (node.textContent || '').toLowerCase().includes(label));
                if (!entry) return false;
                entry.click();
                await sleep(180);
              }
              return true;
            })()
            """);
        return string.Equals(raw?.Trim('"'), "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<List<CatalogTrack>> ScrapeQueueAsync(WebView2 webView)
    {
        var tracks = await WebViewJson.ExecuteAsync<List<CatalogTrack>>(webView, QueueScript) ?? [];
        foreach (var track in tracks)
        {
            track.Href = YoutubeUrlHelper.CanonicalizeHref(track.Href);
            track.ThumbnailUrl = ThumbnailHelper.Upgrade(track.ThumbnailUrl);
        }
        return tracks.Where(track =>
            CatalogTitleHelper.HasRealTitle(track.Title)
            || !YoutubeUrlHelper.IsWatchUrl(track.Href)
            || !string.IsNullOrWhiteSpace(YoutubeUrlHelper.ReadVideoId(track.Href))).ToList();
    }

    public bool HasContent(CatalogPage page)
    {
        return page.Shelves.Any(shelf => shelf.Cards.Count > 0)
            || page.Tracks.Count > 0
            || !string.IsNullOrWhiteSpace(page.Title)
            || !string.IsNullOrWhiteSpace(page.AvatarUrl)
            || !string.IsNullOrWhiteSpace(page.BannerUrl);
    }

    private void UpgradePage(CatalogPage page)
    {
        page.ThumbnailUrl = ThumbnailHelper.KeepOriginal(page.ThumbnailUrl);
        page.BannerUrl = ThumbnailHelper.KeepOriginal(page.BannerUrl);
        page.AvatarUrl = ThumbnailHelper.KeepOriginal(page.AvatarUrl);
        foreach (var shelf in page.Shelves)
        {
            shelf.Cards.RemoveAll(card => YoutubeUrlHelper.IsWatchUrl(card.Href) && !CatalogTitleHelper.HasRealTitle(card.Title));
            foreach (var card in shelf.Cards)
            {
                card.Href = YoutubeUrlHelper.CanonicalizeHref(card.Href);
                card.ChannelHref = YoutubeUrlHelper.CanonicalizeHref(card.ChannelHref);
                card.ThumbnailUrl = ThumbnailHelper.KeepOriginal(card.ThumbnailUrl);
                if (string.IsNullOrWhiteSpace(card.MediaKind))
                    card.MediaKind = HomeShelfRenderer.ResolveMediaKind(card);
            }
        }
        page.Tracks.RemoveAll(track => YoutubeUrlHelper.IsWatchUrl(track.Href) && !CatalogTitleHelper.HasRealTitle(track.Title));
        foreach (var track in page.Tracks)
        {
            track.Href = YoutubeUrlHelper.CanonicalizeHref(track.Href);
            track.ChannelHref = YoutubeUrlHelper.CanonicalizeHref(track.ChannelHref);
            track.ThumbnailUrl = ThumbnailHelper.KeepOriginal(track.ThumbnailUrl);
        }
        foreach (var playlist in page.HomePlaylists)
        {
            playlist.Href = YoutubeUrlHelper.CanonicalizeHref(playlist.Href);
            playlist.ThumbnailUrl = ThumbnailHelper.KeepOriginal(playlist.ThumbnailUrl);
        }
    }

    private static string BuildPageScript() => PageScript;

    private const string PageScript = """
        (() => {
          const upgradeThumb = (thumbnailUrl, href) => {
            if (!thumbnailUrl) thumbnailUrl = '';
            if (thumbnailUrl.startsWith('data:')) thumbnailUrl = '';
            if (thumbnailUrl.startsWith('//')) thumbnailUrl = 'https:' + thumbnailUrl;
            if (thumbnailUrl.startsWith('http://')) thumbnailUrl = 'https://' + thumbnailUrl.slice(7);
            if ((!thumbnailUrl || thumbnailUrl.startsWith('data:')) && href && href.includes('watch?v=')) {
              try {
                const videoId = new URL(href).searchParams.get('v');
                if (videoId) thumbnailUrl = 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg';
              } catch {}
            }
            return thumbnailUrl;
          };

          const readThumb = (node, data) => {
            const polymerThumbs =
              data.thumbnailRenderer?.musicThumbnailRenderer?.thumbnail?.thumbnails ||
              data.thumbnail?.thumbnails ||
              data.thumbnailRenderer?.croppedSquareThumbnailRenderer?.thumbnail?.thumbnails ||
              [];
            let thumbnailUrl = polymerThumbs.length ? polymerThumbs[polymerThumbs.length - 1].url : '';
            const img = node.querySelector('img');
            const shadow = node.querySelector('yt-img-shadow');
            const shadowImg = shadow && (shadow.querySelector('img') || (shadow.shadowRoot && shadow.shadowRoot.querySelector('img')));
            if (!thumbnailUrl && img) thumbnailUrl = img.getAttribute('data-src') || img.getAttribute('data-thumb') || img.getAttribute('data-lazy-src') || '';
            if (!thumbnailUrl && img) thumbnailUrl = img.currentSrc || img.src || img.getAttribute('src') || '';
            if (!thumbnailUrl && shadowImg) thumbnailUrl = shadowImg.getAttribute('data-src') || shadowImg.currentSrc || shadowImg.src || shadowImg.getAttribute('src') || '';
            if (!thumbnailUrl && shadow) thumbnailUrl = shadow.getAttribute('src') || shadow.src || '';
            if (thumbnailUrl && String(thumbnailUrl).startsWith('data:')) thumbnailUrl = '';
            return thumbnailUrl;
          };

          const readVideoId = (node, data) => {
            return data.videoId ||
              data.playlistItemData?.videoId ||
              data.navigationEndpoint?.watchEndpoint?.videoId ||
              data.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId ||
              data.overlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId ||
              node.getAttribute('video-id') ||
              node.getAttribute('data-video-id') ||
              '';
          };

          const readHref = (node, data) => {
            const videoId = readVideoId(node, data);
            const playlistId =
              data.playlistId ||
              data.playlistItemData?.playlistId ||
              data.navigationEndpoint?.watchEndpoint?.playlistId ||
              '';
            if (videoId) {
              let href = 'https://music.youtube.com/watch?v=' + videoId;
              if (playlistId) href += '&list=' + playlistId;
              return href;
            }
            const watchLink = node.querySelector('a[href*="watch?v="], a[href*="watch?v%3D"]');
            if (watchLink && watchLink.href) return watchLink.href;
            const browseEndpoint = data.navigationEndpoint?.browseEndpoint;
            const link = node.querySelector('a[href*="playlist"], a[href*="browse"], a[href*="channel"], a[href*="profile"], a[href]');
            if (browseEndpoint?.browseId) {
              return browseEndpoint.browseId.startsWith('VL')
                ? 'https://music.youtube.com/playlist?list=' + browseEndpoint.browseId.slice(2)
                : 'https://music.youtube.com/browse/' + browseEndpoint.browseId;
            }
            if (link && link.href) {
              try {
                const parsed = new URL(link.href, location.href);
                if (parsed.pathname.startsWith('/channel/'))
                  return 'https://music.youtube.com/browse/' + parsed.pathname.slice('/channel/'.length);
              } catch {}
              return link.href;
            }
            return '';
          };

          const readCard = (node) => {
            const data = node.data || {};
            const titleEl = node.querySelector('.title, yt-formatted-string.title, .ytmusic-responsive-list-item-renderer .title');
            const subtitleEl = node.querySelector('.secondary-flex-columns yt-formatted-string, .secondary-flex-columns, .subtitle, yt-formatted-string.subtitle, .byline');
            const durationEl = node.querySelector('.duration, yt-formatted-string.duration, .fixed-column');
            const href = readHref(node, data);
            const title = titleEl ? titleEl.textContent.trim() : (data.title?.simpleText || (Array.isArray(data.title?.runs) ? data.title.runs.map((run) => run.text || '').join('') : '') || '');
            const runText = (value) => Array.isArray(value?.runs) ? value.runs.map((run) => run.text || '').join('') : (value?.simpleText || '');
            const flexText = (column) => runText(column?.musicResponsiveListItemFlexColumnRenderer?.text);
            let subtitle = subtitleEl ? subtitleEl.textContent.replace(/\s+/g, ' ').trim() : '';
            if (!subtitle) subtitle = (flexText(data.flexColumns?.[1]) || runText(data.subtitle) || runText(data.shortBylineText) || runText(data.longBylineText) || '').replace(/\s+/g, ' ').trim();
            if (subtitle === title) subtitle = '';
            if (subtitle.includes('•')) subtitle = subtitle.split('•')[0].trim();
            if (title && subtitle.endsWith(title)) subtitle = subtitle.slice(0, subtitle.length - title.length).trim();
            const thumbnailUrl = upgradeThumb(readThumb(node, data), href);
            const duration = durationEl ? durationEl.textContent.trim() : '';
            const mediaKind = readMediaKind(node, data, href, subtitle);
            const channelHref = readChannelHref(node, data);
            if (!title && !href) return null;
            if (href.includes('watch?v=') && (!title || (title.length === 11 && /^[a-zA-Z0-9_-]+$/.test(title)))) return null;
            return { title, subtitle, thumbnailUrl, href, channelHref, duration, mediaKind };
          };

          const readChannelHref = (node, data) => {
            const runs = data.subtitle?.runs || data.shortBylineText?.runs || data.longBylineText?.runs || data.flexColumns?.[1]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs || [];
            for (const run of runs) {
              const browseId = run?.navigationEndpoint?.browseEndpoint?.browseId || '';
              if (browseId.startsWith('UC')) return 'https://music.youtube.com/browse/' + browseId;
            }
            const link = node.querySelector('a[href*="/browse/UC"], a[href*="/channel/UC"], a[href*="/browse/MPLA"]');
            if (link && link.href) {
              try {
                const parsed = new URL(link.href, location.href);
                if (parsed.pathname.startsWith('/channel/'))
                  return 'https://music.youtube.com/browse/' + parsed.pathname.slice('/channel/'.length);
                return parsed.origin + parsed.pathname;
              } catch {}
            }
            return '';
          };

          const readMediaKind = (node, data, href, subtitle) => {
            const pageType = data.navigationEndpoint?.browseEndpoint?.browseEndpointContextSupportedConfigs?.browseEndpointContextMusicConfig?.pageType || '';
            const watchConfig = data.navigationEndpoint?.watchEndpoint?.watchEndpointMusicSupportedConfigs?.watchEndpointMusicConfig?.musicVideoType || '';
            const text = ((subtitle || '') + ' ' + (node.textContent || '')).toLowerCase();
            if (pageType.includes('ALBUM') || text.startsWith('album')) return 'album';
            if (pageType.includes('ARTIST') || text.startsWith('artist')) return 'artist';
            if (pageType.includes('USER') || pageType.includes('PROFILE') || (href || '').includes('/profile') || /\bprofiles?\b/.test(text)) return 'profile';
            if (pageType.includes('PLAYLIST') || (href || '').includes('playlist')) return 'playlist';
            if (watchConfig.includes('OMV') || watchConfig.includes('UGC') || text.includes('video') || /\bviews\b/.test(text)) return 'video';
            if ((href || '').includes('watch?v=') || data.videoId) return text.includes('song') ? 'song' : (/\bviews\b/.test(text) ? 'video' : 'song');
            return '';
          };

          const shelves = [];
          const shelfSelector = (location.pathname || '').startsWith('/playlist') || (location.href || '').includes('list=')
            ? 'ytmusic-carousel-shelf-renderer, ytmusic-immersive-carousel-shelf-renderer, ytmusic-card-shelf-renderer'
            : 'ytmusic-carousel-shelf-renderer, ytmusic-shelf-renderer, ytmusic-immersive-carousel-shelf-renderer, ytmusic-card-shelf-renderer';
          document.querySelectorAll(shelfSelector).forEach((shelfNode) => {
            const titleNode = shelfNode.querySelector('.title, yt-formatted-string.title, h2');
            const title = titleNode ? titleNode.textContent.trim() : 'Shelf';
            const cards = [];
            shelfNode.querySelectorAll('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer').forEach((cardNode) => {
              const card = readCard(cardNode);
              if (card) cards.push(card);
            });
            if (cards.length) shelves.push({ title, cards });
          });

          const tracks = [];
          const pathName = location.pathname || '';
          if (!pathName.startsWith('/search')) {
            document.querySelectorAll('ytmusic-playlist-shelf-renderer ytmusic-responsive-list-item-renderer, ytmusic-shelf-renderer ytmusic-responsive-list-item-renderer').forEach((trackNode) => {
              const track = readCard(trackNode);
              if (track) tracks.push(track);
            });
          }

          const header = document.querySelector('ytmusic-responsive-header-renderer, ytmusic-detail-header-renderer, ytmusic-immersive-header-renderer, ytmusic-visual-header-renderer, ytmusic-header-renderer, ytmusic-tabbed-header-renderer');
          const headerTitle = header?.querySelector('.title, yt-formatted-string.title, h1, h2')
            || document.querySelector('ytmusic-immersive-header-renderer .title, ytmusic-header-renderer .title, ytmusic-visual-header-renderer .title');
          const headerSubtitle = header?.querySelector('.subtitle, yt-formatted-string.subtitle, .second-subtitle');
          const headerImg = header?.querySelector('img');
          let headerThumb = headerImg ? (headerImg.currentSrc || headerImg.src || headerImg.getAttribute('src') || '') : '';
          headerThumb = upgradeThumb(headerThumb, location.href);

          const path = (location.pathname || '').toLowerCase();
          let kind = 'detail';
          if (path === '/' || path === '') kind = 'home';
          else if (path.startsWith('/explore')) kind = 'explore';
          else if (path.startsWith('/library')) kind = 'library';
          else if (path.startsWith('/search')) kind = 'search';
          else if (path.startsWith('/watch')) kind = 'player';
          else if (path.startsWith('/channel') || path.startsWith('/profile') || path.startsWith('/browse/uc') || path.startsWith('/browse/browse/uc')) kind = 'profile';

          const readButtonState = (selectors) => {
            for (const selector of selectors) {
              const node = document.querySelector(selector);
              if (!node) continue;
              const pressed = node.getAttribute('aria-pressed') === 'true'
                || node.getAttribute('aria-checked') === 'true'
                || node.hasAttribute('checked')
                || /saved|subscribed|liked|remove|unsubscribe/i.test(node.getAttribute('aria-label') || node.textContent || '');
              return { found: true, on: pressed };
            }
            return { found: false, on: false };
          };

          let bannerUrl = '';
          let avatarUrl = headerThumb;
          const bannerImg = document.querySelector('ytmusic-immersive-header-renderer img, ytmusic-visual-header-renderer img, ytmusic-header-renderer .background img, #background img');
          if (bannerImg) bannerUrl = upgradeThumb(bannerImg.currentSrc || bannerImg.src || bannerImg.getAttribute('src') || '', location.href);
          if (!bannerUrl) {
            const bannerHost = document.querySelector('ytmusic-immersive-header-renderer, ytmusic-visual-header-renderer, ytmusic-header-renderer');
            const bannerStyle = bannerHost ? getComputedStyle(bannerHost).backgroundImage : '';
            const bannerMatch = /url\(["']?(.*?)["']?\)/.exec(bannerStyle || '');
            if (bannerMatch) bannerUrl = upgradeThumb(bannerMatch[1], location.href);
          }
          const avatarImg = document.querySelector('ytmusic-immersive-header-renderer #avatar img, ytmusic-header-renderer img, ytmusic-responsive-header-renderer img');
          if (avatarImg) avatarUrl = upgradeThumb(avatarImg.currentSrc || avatarImg.src || avatarImg.getAttribute('src') || '', location.href);

          const saveState = readButtonState([
            'ytmusic-responsive-header-renderer [aria-label*="Save" i]',
            'ytmusic-detail-header-renderer [aria-label*="Save" i]',
            'button[aria-label*="Save to library" i]',
            'button[aria-label*="Saved" i]'
          ]);
          const likeState = readButtonState([
            'ytmusic-responsive-header-renderer [aria-label*="Like" i]',
            'ytmusic-detail-header-renderer [aria-label*="Like" i]',
            'button[aria-label*="Like" i]'
          ]);
          const subscribeState = readButtonState([
            'button[aria-label*="Subscribe" i]',
            'button[aria-label*="Subscribed" i]',
            'ytmusic-subscribe-button-renderer button',
            '#subscribe-button button'
          ]);

          const tabs = [];
          if (kind === 'search') {
            shelves.length = 0;
            const seen = new Set();
            const addShelf = (title, nodes) => {
              const cards = [];
              nodes.forEach((node) => {
                const card = readCard(node);
                if (!card) return;
                const key = (card.href || '') + '|' + (card.title || '');
                if (seen.has(key)) return;
                seen.add(key);
                cards.push(card);
              });
              if (cards.length) shelves.push({ title: title || 'results', cards });
            };

            const topShelf = document.querySelector('ytmusic-search-page ytmusic-card-shelf-renderer, ytmusic-card-shelf-renderer');
            if (topShelf) {
              const topTitle = topShelf.querySelector('.title, yt-formatted-string.title, h2');
              addShelf(topTitle ? topTitle.textContent.trim() : 'top result', topShelf.querySelectorAll('ytmusic-responsive-list-item-renderer, ytmusic-two-row-item-renderer'));
            }

            document.querySelectorAll('ytmusic-search-page ytmusic-shelf-renderer, ytmusic-search-page ytmusic-carousel-shelf-renderer, ytmusic-search-page ytmusic-immersive-carousel-shelf-renderer').forEach((shelfNode) => {
              const titleNode = shelfNode.querySelector('.title, yt-formatted-string.title, h2');
              addShelf(titleNode ? titleNode.textContent.trim() : 'results', shelfNode.querySelectorAll('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer'));
            });

            const leftovers = [];
            document.querySelectorAll('ytmusic-search-page ytmusic-responsive-list-item-renderer, ytmusic-search-page ytmusic-two-row-item-renderer').forEach((node) => {
              const card = readCard(node);
              if (!card) return;
              const key = (card.href || '') + '|' + (card.title || '');
              if (seen.has(key)) return;
              seen.add(key);
              leftovers.push(card);
            });
            if (leftovers.length) shelves.push({ title: leftovers.length > 8 ? 'results' : 'more', cards: leftovers });

            document.querySelectorAll('ytmusic-search-page ytmusic-chip-cloud-chip-renderer, ytmusic-search-page yt-chip-cloud-chip-renderer, ytmusic-chip-cloud-chip-renderer').forEach((chip) => {
              const title = (chip.textContent || '').replace(/\s+/g, ' ').trim();
              if (!title) return;
              const selected = chip.hasAttribute('selected')
                || chip.getAttribute('aria-selected') === 'true'
                || chip.classList.contains('selected')
                || !!chip.querySelector('[aria-selected="true"], [selected]');
              if (!tabs.some((tab) => tab.title.toLowerCase() === title.toLowerCase()))
                tabs.push({ title, selected });
            });
          }

          if ((kind === 'library' || kind === 'detail' || kind === 'profile') && shelves.length === 0) {
            const cards = [];
            document.querySelectorAll('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer').forEach((node) => {
              const card = readCard(node);
              if (card) cards.push(card);
            });
            if (cards.length && tracks.length === 0) shelves.push({ title: kind === 'library' ? 'library' : 'items', cards });
          }

          const textFrom = (value) => {
            if (!value) return '';
            if (typeof value === 'string') return value.replace(/\s+/g, ' ').trim();
            if (value.simpleText) return String(value.simpleText).replace(/\s+/g, ' ').trim();
            if (Array.isArray(value.runs)) return value.runs.map((run) => run && run.text ? run.text : '').join('').replace(/\s+/g, ' ').trim();
            return '';
          };
          const thumbFrom = (value) => {
            const bags = [];
            if (value?.thumbnails) bags.push(value.thumbnails);
            if (value?.thumbnail?.thumbnails) bags.push(value.thumbnail.thumbnails);
            if (value?.thumbnailRenderer?.musicThumbnailRenderer?.thumbnail?.thumbnails)
              bags.push(value.thumbnailRenderer.musicThumbnailRenderer.thumbnail.thumbnails);
            for (const thumbs of bags) {
              if (thumbs.length) return thumbs[thumbs.length - 1].url || '';
            }
            return '';
          };
          const channelFromRuns = (value) => {
            const runs = value?.runs || [];
            for (const run of runs) {
              const browseId = run?.navigationEndpoint?.browseEndpoint?.browseId || '';
              if (browseId.startsWith('UC')) return 'https://music.youtube.com/browse/' + browseId;
            }
            return '';
          };
          const cardFromRenderer = (data) => {
            if (!data) return null;
            const videoId = data.videoId || data.playlistItemData?.videoId || data.navigationEndpoint?.watchEndpoint?.videoId || '';
            const playlistId = data.playlistId || data.navigationEndpoint?.watchEndpoint?.playlistId || data.navigationEndpoint?.browseEndpoint?.browseId || '';
            let href = '';
            if (videoId) href = 'https://music.youtube.com/watch?v=' + videoId + (data.navigationEndpoint?.watchEndpoint?.playlistId ? '&list=' + data.navigationEndpoint.watchEndpoint.playlistId : '');
            else if (typeof playlistId === 'string' && playlistId.startsWith('VL')) href = 'https://music.youtube.com/playlist?list=' + playlistId.slice(2);
            else if (data.navigationEndpoint?.browseEndpoint?.browseId) href = 'https://music.youtube.com/browse/' + data.navigationEndpoint.browseEndpoint.browseId;
            const title = textFrom(data.title) || textFrom(data.headline);
            if (href.includes('watch?v=') && (!title || (title.length === 11 && /^[a-zA-Z0-9_-]+$/.test(title)))) return null;
            if (!title && !href) return null;
            const subtitle = textFrom(data.subtitle) || textFrom(data.shortBylineText) || textFrom(data.longBylineText);
            const musicVideoType = data.navigationEndpoint?.watchEndpoint?.watchEndpointMusicSupportedConfigs?.watchEndpointMusicConfig?.musicVideoType || '';
            const browseId = data.navigationEndpoint?.browseEndpoint?.browseId || '';
            const mediaKind = musicVideoType.includes('OMV') || musicVideoType.includes('UGC')
              ? 'video'
              : (videoId ? 'song' : (href.includes('playlist') || browseId.startsWith('VL') || (typeof playlistId === 'string' && playlistId.startsWith('VL')) ? 'playlist' : (browseId.startsWith('MPRE') || href.includes('/browse/MPRE') ? 'album' : '')));
            return {
              title,
              subtitle,
              thumbnailUrl: upgradeThumb(thumbFrom(data), href),
              href,
              channelHref: channelFromRuns(data.subtitle) || channelFromRuns(data.shortBylineText) || channelFromRuns(data.longBylineText),
              duration: textFrom(data.lengthText) || '',
              mediaKind,
              videoId
            };
          };
          const readInitialDataPage = () => {
            const shelvesOut = [];
            const tracksOut = [];
            const walk = (node) => {
              if (!node || typeof node !== 'object') return;
              const shelf = node.musicCarouselShelfRenderer || node.musicShelfRenderer || node.musicImmersiveCarouselShelfRenderer;
              if (shelf) {
                const title = textFrom(shelf.header?.musicCarouselShelfBasicHeaderRenderer?.title) || textFrom(shelf.title) || 'Shelf';
                const cards = [];
                (shelf.contents || []).forEach((item) => {
                  const card = cardFromRenderer(item.musicTwoRowItemRenderer || item.musicResponsiveListItemRenderer || item.musicMultiRowListItemRenderer);
                  if (card) cards.push(card);
                });
                if (cards.length) shelvesOut.push({ title, cards });
              }
              const listItem = node.musicResponsiveListItemRenderer;
              if (listItem) {
                const card = cardFromRenderer(listItem);
                if (card && card.href.includes('watch?v=')) tracksOut.push(card);
              }
              if (Array.isArray(node)) node.forEach(walk);
              else Object.keys(node).forEach((key) => walk(node[key]));
            };
            try { walk(window.ytInitialData); } catch {}
            return { shelves: shelvesOut, tracks: tracksOut, title: '', subtitle: '' };
          };
          const readAccountName = () => {
            const cfg = window.ytcfg && window.ytcfg.data_ ? window.ytcfg.data_ : {};
            return cfg.ACCOUNT_NAME || cfg.USER_ACCOUNT_NAME || cfg.LOGGED_IN_USER_NAME || document.querySelector('ytmusic-settings-button')?.getAttribute('aria-label') || '';
          };
          const readHomePlaylists = () => {
            const cards = [];
            document.querySelectorAll('ytmusic-carousel-shelf-renderer, ytmusic-shelf-renderer').forEach((shelfNode) => {
              const titleNode = shelfNode.querySelector('.title, yt-formatted-string.title, h2');
              const title = titleNode ? titleNode.textContent.trim().toLowerCase() : '';
              if (!title.includes('playlist') && !title.includes('library')) return;
              shelfNode.querySelectorAll('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer').forEach((cardNode) => {
                const card = readCard(cardNode);
                if (card && (card.mediaKind === 'playlist' || (card.href || '').includes('playlist'))) cards.push(card);
              });
            });
            return cards.slice(0, 16);
          };

          const accountName = readAccountName();
          const homePlaylists = kind === 'home' ? readHomePlaylists() : [];
          const jsonPage = readInitialDataPage();
          const albumOrPlaylist = path.startsWith('/playlist') || path.includes('/browse/mpre') || (location.href || '').toLowerCase().includes('list=olak');
          if (jsonPage && !albumOrPlaylist) {
            if ((!shelves.length || shelves.every((shelf) => !shelf.cards.length)) && jsonPage.shelves?.length)
              shelves.push(...jsonPage.shelves);
            if (!tracks.length && jsonPage.tracks?.length)
              tracks.push(...jsonPage.tracks);
            if (!headerTitle && jsonPage.title) {
              /* keep DOM title when present */
            }
          }

          return {
            kind,
            title: headerTitle ? headerTitle.textContent.trim() : (jsonPage?.title || (document.title || '').replace(' - YouTube Music', '')),
            subtitle: headerSubtitle ? headerSubtitle.textContent.replace(/\s+/g, ' ').trim() : (jsonPage?.subtitle || ''),
            thumbnailUrl: headerThumb,
            bannerUrl,
            avatarUrl,
            accountName,
            homePlaylists,
            isSubscribed: subscribeState.on,
            isSaved: saveState.on,
            isLiked: likeState.on,
            href: location.href,
            shelves,
            tracks,
            tabs
          };
        })()
        """;

    private const string QueueScript = """
        (() => {
          if (typeof window.__leafReadQueue === 'function') return window.__leafReadQueue();
          const playerBar = document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-player-bar:not(#top-player-bar)') || document.querySelector('ytmusic-player-bar');
          const api = (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
          let data = null;
          try { data = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null; } catch {}
          if (data && data.video_id) {
            return [{
              title: data.title || '',
              subtitle: data.author || '',
              thumbnailUrl: 'https://i.ytimg.com/vi/' + data.video_id + '/hqdefault.jpg',
              href: 'https://music.youtube.com/watch?v=' + data.video_id,
              duration: ''
            }];
          }
          return [];
        })()
        """;
}
