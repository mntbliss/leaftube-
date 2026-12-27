using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

using leaftube.Models;

namespace leaftube.Legacy.Scrape;

internal sealed class HiddenSessionService
{
    private readonly WebView2 webView;
    private readonly WebView2 playerWebView;
    private readonly YoutubePlayerService catalogNav;
    private readonly YoutubePlayerService playerService;
    private readonly CatalogScrapeService catalogScrapeService;
    private int generation;
    private int playGeneration;

    public HiddenSessionService(WebView2 catalogWebView, WebView2 playerWebView, YoutubePlayerService catalogNav, YoutubePlayerService playerService, CatalogScrapeService catalogScrapeService)
    {
        webView = catalogWebView;
        this.playerWebView = playerWebView;
        this.catalogNav = catalogNav;
        this.playerService = playerService;
        this.catalogScrapeService = catalogScrapeService;
    }

    public string LastUrl { get; private set; } = "";
    public bool HasCompletedFirstNavigation { get; set; }
    private string urlBeforeNavigate = "";
    private string playlistIdBeforeNavigate = "";
    private bool sawRequestedAlbumBrowse;
    private readonly Dictionary<string, string> albumPlaylistByBrowseId = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim sessionLock = new(1, 1);

    public int BeginGeneration() => ++generation;

    public bool IsCurrent(int token) => token == generation;

    public int BeginPlay() => ++playGeneration;

    public bool IsPlayCurrent(int token) => token == playGeneration;

    public async Task NavigateAsync(string url, int token)
    {
        await sessionLock.WaitAsync();
        try
        {
            if (webView.CoreWebView2 is null || !IsCurrent(token)) return;
            var currentUrl = await catalogNav.ReadCurrentUrlAsync();
            if (!IsCurrent(token)) return;
            urlBeforeNavigate = currentUrl;
            playlistIdBeforeNavigate = YoutubeUrlHelper.IsAlbumPlaylistUrl(currentUrl) ? YoutubeUrlHelper.ReadPlaylistId(currentUrl) : "";
            sawRequestedAlbumBrowse = YoutubeUrlHelper.UrlContainsAlbumBrowseId(currentUrl, url);
            if (RequestMatchesCurrent(currentUrl, url) && await IsPageReadyAsync(url))
            {
                if (!IsCurrent(token)) return;
                LastUrl = currentUrl;
                return;
            }

            if (HasCompletedFirstNavigation && currentUrl.Contains("music.youtube.com", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsCurrent(token)) return;
                await catalogNav.NavigateInsideAsync(url);
                if (!IsCurrent(token)) return;
                if (await WaitUntilMatchedAsync(url, token) && await AlbumLeftPreviousPageAsync(url))
                {
                    if (!IsCurrent(token)) return;
                    LastUrl = await catalogNav.ReadCurrentUrlAsync();
                    return;
                }
            }

            if (!IsCurrent(token) || webView.CoreWebView2 is null) return;
            webView.CoreWebView2.Navigate(url);
            LastUrl = url;
            await WaitUntilMatchedAsync(url, token);
            if (!IsCurrent(token)) return;
            LastUrl = await catalogNav.ReadCurrentUrlAsync();
        }
        finally
        {
            sessionLock.Release();
        }
    }

    public async Task<CatalogPage> LoadPageAsync(string url, int token)
    {
        await NavigateAsync(url, token);
        if (!IsCurrent(token)) return new CatalogPage();
        CatalogPage page = new();
        var isSearch = url.Contains("/search", StringComparison.OrdinalIgnoreCase);
        var maxAttempts = YoutubeUrlHelper.IsAlbumUrl(url) ? 28 : isSearch ? 18 : 16;
        for (var attempt = 0; attempt < maxAttempts && IsCurrent(token); attempt++)
        {
            if (isSearch)
                await RevealSearchImagesAsync();
            var currentUrl = await catalogNav.ReadCurrentUrlAsync();
            page = await catalogScrapeService.ScrapeAsync(webView, url);
            var urlReady = RequestMatchesCurrent(currentUrl, url)
                || RequestMatchesCurrent(page.Href, url);
            var hasBody = page.Shelves.Count > 0 || page.Tracks.Count > 0
                || (string.Equals(page.Kind, "profile", StringComparison.OrdinalIgnoreCase)
                    && (!string.IsNullOrWhiteSpace(page.Title) || !string.IsNullOrWhiteSpace(page.AvatarUrl) || !string.IsNullOrWhiteSpace(page.BannerUrl)));
            if (urlReady && catalogScrapeService.HasContent(page) && hasBody && PageBodyMatchesRequest(page, url) && AlbumPageLooksLoaded(page, url))
            {
                page.RequestedHref = url;
                RememberAlbumPlaylist(url, currentUrl, page.Href);
                return page;
            }
            await Task.Delay(attempt < 4 ? 40 : 70);
        }

        if ((YoutubeUrlHelper.PageMatchesRequest(page.Kind, page.Href, url)
            || RequestMatchesCurrent(page.Href, url))
            && PageBodyMatchesRequest(page, url)
            && AlbumPageLooksLoaded(page, url))
        {
            page.RequestedHref = url;
            RememberAlbumPlaylist(url, page.Href, page.Href);
            return page;
        }

        return new CatalogPage();
    }

    private static bool PageBodyMatchesRequest(CatalogPage page, string url)
    {
        var listId = YoutubeUrlHelper.ReadPlaylistId(url);
        if (string.IsNullOrWhiteSpace(listId)) return true;
        if (page.Tracks.Count == 0) return YoutubeUrlHelper.UrlMatchesRequest(page.Href, url);
        var tracksHaveList = page.Tracks.Take(8).Any(track => (track.Href ?? "").Contains("list=", StringComparison.OrdinalIgnoreCase));
        if (!tracksHaveList) return YoutubeUrlHelper.UrlMatchesRequest(page.Href, url);
        return page.Tracks.Take(8).Any(track =>
            (track.Href ?? "").Contains("list=" + listId, StringComparison.OrdinalIgnoreCase)
            || (track.Href ?? "").Contains(listId, StringComparison.OrdinalIgnoreCase));
    }

    public async Task ExpandSearchResultsAsync(int token)
    {
        var lastCount = 0;
        var stable = 0;
        for (var attempt = 0; attempt < 10 && IsCurrent(token); attempt++)
        {
            if (!IsCurrent(token)) return;
            await RevealSearchImagesAsync();
            var raw = await webView.ExecuteScriptAsync("typeof window.__leafExpandSearchResults === 'function' ? window.__leafExpandSearchResults() : 0");
            if (!IsCurrent(token)) return;
            var count = 0;
            _ = int.TryParse(raw, out count);
            if (count <= lastCount) stable++;
            else stable = 0;
            lastCount = Math.Max(lastCount, count);
            if (count >= 48 || stable >= 2) return;
            await Task.Delay(140);
        }
    }

    public async Task<CatalogPage> ExpandSearchPageAsync(string url, CatalogPage page, int token)
    {
        await ExpandSearchResultsAsync(token);
        if (!IsCurrent(token)) return page;
        var expanded = await catalogScrapeService.ScrapeAsync(webView, url);
        return catalogScrapeService.HasContent(expanded) ? expanded : page;
    }

    public async Task<CatalogPage> LoadSearchSliceAsync(string url, string tab, int token)
    {
        await NavigateAsync(url, token);
        await SelectSearchTabAsync(tab, token);
        await ExpandSearchResultsAsync(token);
        return await catalogScrapeService.ScrapeAsync(webView, url);
    }

    public static CatalogPage MergeSearchPages(CatalogPage primary, CatalogPage songs, CatalogPage videos)
    {
        var merged = new CatalogPage
        {
            Kind = "search",
            Title = primary.Title,
            Subtitle = primary.Subtitle,
            ThumbnailUrl = primary.ThumbnailUrl,
            Href = primary.Href,
            Tabs = primary.Tabs.Count > 0 ? primary.Tabs : songs.Tabs.Count > 0 ? songs.Tabs : videos.Tabs,
        };
        var seen = new Dictionary<string, HomeCard>(StringComparer.OrdinalIgnoreCase);
        void AddShelf(string title, IEnumerable<HomeCard> cards)
        {
            var unique = new List<HomeCard>();
            foreach (var card in cards)
            {
                var key = (card.Href ?? "") + "|" + (card.Title ?? "");
                if (string.IsNullOrWhiteSpace(card.Title) && string.IsNullOrWhiteSpace(card.Href)) continue;
                if (seen.TryGetValue(key, out var existing))
                {
                    if (!HasCardArt(existing) && HasCardArt(card))
                    {
                        existing.ThumbnailUrl = card.ThumbnailUrl;
                    }
                    continue;
                }
                seen[key] = card;
                unique.Add(card);
            }
            if (unique.Count > 0)
                merged.Shelves.Add(new HomeShelf { Title = title, Cards = unique });
        }

        AddShelf("songs", songs.Shelves.SelectMany(shelf => shelf.Cards).Where(card => card.MediaKind is "song" or "" && (card.Href ?? "").Contains("watch?v=", StringComparison.OrdinalIgnoreCase)));
        AddShelf("videos", videos.Shelves.SelectMany(shelf => shelf.Cards).Where(card => (card.Href ?? "").Contains("watch?v=", StringComparison.OrdinalIgnoreCase)));
        foreach (var shelf in primary.Shelves)
            AddShelf(shelf.Title, shelf.Cards);
        return merged.Shelves.Count > 0 ? merged : primary;
    }

    public async Task SelectSearchTabAsync(string tab, int token)
    {
        await sessionLock.WaitAsync();
        try
        {
            await SelectSearchTabUnlockedAsync(tab, token);
        }
        finally
        {
            sessionLock.Release();
        }
    }

    private async Task SelectSearchTabUnlockedAsync(string tab, int token)
    {
        if (!IsCurrent(token)) return;
        var wantedTab = (tab ?? "all").Trim();
        var before = await catalogScrapeService.ScrapeAsync(webView, LastUrl);
        var beforeSignature = SearchSignature(before);
        var encodedTab = JsonSerializer.Serialize(wantedTab);
        await webView.ExecuteScriptAsync("typeof window.__leafSelectSearchTab === 'function' ? window.__leafSelectSearchTab(" + encodedTab + ") : 'missing'");
        for (var attempt = 0; attempt < 18 && IsCurrent(token); attempt++)
        {
            await Task.Delay(attempt == 0 ? 220 : 180);
            var selectedRaw = await webView.ExecuteScriptAsync("typeof window.__leafSelectedSearchTab === 'function' ? window.__leafSelectedSearchTab() : ''");
            var selectedTab = "";
            try { selectedTab = JsonSerializer.Deserialize<string>(selectedRaw) ?? ""; } catch { selectedTab = selectedRaw.Trim('"'); }
            var tabReady = string.Equals(wantedTab, "all", StringComparison.OrdinalIgnoreCase)
                ? string.IsNullOrWhiteSpace(selectedTab)
                : string.Equals(selectedTab, wantedTab, StringComparison.OrdinalIgnoreCase);
            await RevealSearchImagesAsync();
            var page = await catalogScrapeService.ScrapeAsync(webView, LastUrl);
            var signature = SearchSignature(page);
            if (tabReady && catalogScrapeService.HasContent(page) && (page.Shelves.Count > 0 || page.Tracks.Count > 0) && (signature != beforeSignature || attempt > 6))
                return;
        }
    }

    public async Task RevealSearchImagesAsync()
    {
        try
        {
            await webView.ExecuteScriptAsync("typeof window.__leafRevealSearchImages === 'function' ? window.__leafRevealSearchImages() : false");
        }
        catch
        {
        }
    }

    public static bool SearchPageHasArt(CatalogPage page)
    {
        foreach (var card in page.Shelves.SelectMany(shelf => shelf.Cards).Concat(page.Tracks.Select(track => new HomeCard { Href = track.Href, ThumbnailUrl = track.ThumbnailUrl })))
        {
            if (YoutubeUrlHelper.IsWatchUrl(card.Href)) continue;
            if (!HasCardArt(card)) return false;
        }
        return true;
    }

    public static bool HasCardArt(HomeCard card) =>
        !string.IsNullOrWhiteSpace(ThumbnailHelper.KeepOriginal(card.ThumbnailUrl));

    public async Task PlayHrefAsync(string href, int token, double startSeconds = 0)
    {
        if (string.IsNullOrWhiteSpace(href) || !IsPlayCurrent(token)) return;
        var wantedVideoId = ReadVideoId(href);

        if (playerWebView.CoreWebView2 is not null)
        {
            var encodedVideoId = JsonSerializer.Serialize(wantedVideoId);
            var encodedPlaylistId = JsonSerializer.Serialize(ReadPlaylistId(href));
            var encodedHref = JsonSerializer.Serialize(href);
            var encodedStart = JsonSerializer.Serialize(startSeconds);
            await playerWebView.ExecuteScriptAsync($$"""
                (() => {
                  window.__leafWantPlayerPage = false;
                  if ({{encodedVideoId}} && typeof window.__leafPlayVideo === 'function') return window.__leafPlayVideo({{encodedVideoId}}, {{encodedPlaylistId}}, {{encodedStart}});
                  if (typeof window.__leafNavigate === 'function') return window.__leafNavigate({{encodedHref}});
                  if (typeof window.__leafOpenHomeCard === 'function') return window.__leafOpenHomeCard({{encodedHref}});
                  return 'missing';
                })()
                """);
        }
        else if (playerWebView.CoreWebView2 is not null && IsPlayCurrent(token))
        {
            playerWebView.CoreWebView2.Navigate(href);
        }

        var started = false;
        for (var attempt = 0; attempt < 24 && IsPlayCurrent(token); attempt++)
        {
            var currentVideoId = await playerService.ReadCurrentVideoIdAsync();
            if (!string.IsNullOrWhiteSpace(wantedVideoId) && string.Equals(currentVideoId, wantedVideoId, StringComparison.OrdinalIgnoreCase))
            {
                started = true;
                break;
            }
            await Task.Delay(120);
        }

        if (!started && !string.IsNullOrWhiteSpace(wantedVideoId) && IsPlayCurrent(token))
        {
            var watchUrl = "https://music.youtube.com/watch?v=" + wantedVideoId;
            var playlistId = ReadPlaylistId(href);
            if (!string.IsNullOrWhiteSpace(playlistId)) watchUrl += "&list=" + playlistId;
            if (!IsPlayCurrent(token)) return;
            await playerService.NavigateInsideAsync(watchUrl);
            for (var attempt = 0; attempt < 20 && IsPlayCurrent(token); attempt++)
            {
                var currentVideoId = await playerService.ReadCurrentVideoIdAsync();
                if (string.Equals(currentVideoId, wantedVideoId, StringComparison.OrdinalIgnoreCase))
                {
                    started = true;
                    break;
                }
                await Task.Delay(120);
            }
        }

        if (!IsPlayCurrent(token)) return;
        await playerService.EnsurePlaybackAsync();
        await playerService.SetVolumeAsync(playerService.LastVolumeLevel);
        await playerService.SetMutedAsync(playerService.LastMuted);
    }

    public async Task WaitUntilReadyAsync(string? expectedUrl, int token)
    {
        await WaitUntilMatchedAsync(expectedUrl, token);
    }

    private async Task<bool> WaitUntilMatchedAsync(string? expectedUrl, int token)
    {
        for (var attempt = 0; attempt < 18 && IsCurrent(token); attempt++)
        {
            if (await IsPageReadyAsync(expectedUrl)) return true;
            if (!string.IsNullOrWhiteSpace(expectedUrl))
            {
                var currentUrl = await catalogNav.ReadCurrentUrlAsync();
                if (RequestMatchesCurrent(currentUrl, expectedUrl) && await HasBrowseBodyAsync())
                    return true;
            }
            await Task.Delay(attempt < 6 ? 50 : 80);
        }
        return false;
    }

    private async Task<bool> HasBrowseBodyAsync()
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync("!!document.querySelector('ytmusic-playlist-shelf-renderer ytmusic-responsive-list-item-renderer, ytmusic-shelf-renderer ytmusic-responsive-list-item-renderer, ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer')");
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private bool RequestMatchesCurrent(string? currentUrl, string? requestedUrl)
    {
        if (string.IsNullOrWhiteSpace(requestedUrl)) return false;
        if (YoutubeUrlHelper.UrlContainsAlbumBrowseId(currentUrl, requestedUrl))
            sawRequestedAlbumBrowse = true;
        return YoutubeUrlHelper.UrlMatchesRequest(currentUrl, requestedUrl)
            || KnownAlbumPlaylistMatches(currentUrl, requestedUrl)
            || YoutubeUrlHelper.AlbumRedirectMatches(currentUrl, requestedUrl, urlBeforeNavigate, sawRequestedAlbumBrowse, playlistIdBeforeNavigate);
    }

    private bool KnownAlbumPlaylistMatches(string? currentUrl, string requestedUrl)
    {
        var browseId = YoutubeUrlHelper.ReadAlbumBrowseId(requestedUrl);
        return !string.IsNullOrWhiteSpace(browseId)
            && albumPlaylistByBrowseId.TryGetValue(browseId, out var playlistUrl)
            && string.Equals(YoutubeUrlHelper.ReadPlaylistId(currentUrl), YoutubeUrlHelper.ReadPlaylistId(playlistUrl), StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(YoutubeUrlHelper.ReadPlaylistId(playlistUrl));
    }

    private async Task<bool> AlbumLeftPreviousPageAsync(string url)
    {
        if (!YoutubeUrlHelper.IsAlbumBrowseUrl(url) || string.IsNullOrWhiteSpace(playlistIdBeforeNavigate))
            return true;
        var currentUrl = await catalogNav.ReadCurrentUrlAsync();
        var currentPlaylistId = YoutubeUrlHelper.ReadPlaylistId(currentUrl);
        return string.IsNullOrWhiteSpace(currentPlaylistId)
            || !string.Equals(currentPlaylistId, playlistIdBeforeNavigate, StringComparison.OrdinalIgnoreCase);
    }

    private static bool AlbumPageLooksLoaded(CatalogPage page, string url)
    {
        if (!YoutubeUrlHelper.IsAlbumBrowseUrl(url) && !YoutubeUrlHelper.IsAlbumUrl(url))
            return true;
        if (page.Tracks.Count == 0) return false;
        if (page.Shelves.Any(shelf =>
        {
            var title = shelf.Title ?? "";
            return title.Contains("for you", StringComparison.OrdinalIgnoreCase)
                || title.Contains("listen together", StringComparison.OrdinalIgnoreCase);
        }))
            return false;
        var pagePlaylistId = YoutubeUrlHelper.ReadPlaylistId(page.Href);
        return string.IsNullOrWhiteSpace(pagePlaylistId)
            || page.Tracks.Take(8).Any(track => (track.Href ?? "").Contains(pagePlaylistId, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(YoutubeUrlHelper.ReadPlaylistId(track.Href)));
    }

    private void RememberAlbumPlaylist(string requestedUrl, string? currentUrl, string? pageHref)
    {
        var browseId = YoutubeUrlHelper.ReadAlbumBrowseId(requestedUrl);
        if (string.IsNullOrWhiteSpace(browseId)) return;
        var playlistUrl = YoutubeUrlHelper.IsAlbumPlaylistUrl(currentUrl) ? currentUrl
            : YoutubeUrlHelper.IsAlbumPlaylistUrl(pageHref) ? pageHref
            : "";
        if (!string.IsNullOrWhiteSpace(playlistUrl))
            albumPlaylistByBrowseId[browseId] = playlistUrl;
    }

    public async Task<bool> IsPageReadyAsync(string? expectedUrl)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(expectedUrl) && YoutubeUrlHelper.IsWatchUrl(expectedUrl))
            {
                var wantedVideoId = ReadVideoId(expectedUrl);
                var currentVideoId = await playerService.ReadCurrentVideoIdAsync();
                return !string.IsNullOrWhiteSpace(wantedVideoId)
                    && string.Equals(currentVideoId, wantedVideoId, StringComparison.OrdinalIgnoreCase);
            }

            if (!string.IsNullOrWhiteSpace(expectedUrl))
            {
                var currentUrl = await catalogNav.ReadCurrentUrlAsync();
                if (!RequestMatchesCurrent(currentUrl, expectedUrl))
                    return false;
                if (KnownAlbumPlaylistMatches(currentUrl, expectedUrl)
                    || YoutubeUrlHelper.AlbumRedirectMatches(currentUrl, expectedUrl, urlBeforeNavigate, sawRequestedAlbumBrowse, playlistIdBeforeNavigate))
                    return await HasBrowseBodyAsync();
            }

            var encodedExpectedUrl = JsonSerializer.Serialize(expectedUrl ?? "");
            var raw = await webView.ExecuteScriptAsync("typeof window.__leafPageReady === 'function' ? window.__leafPageReady(" + encodedExpectedUrl + " || undefined) : false");
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string SearchSignature(CatalogPage page) =>
        string.Join("|", page.Shelves.SelectMany(shelf => shelf.Cards.Select(card => card.Href + card.Title)).Take(12));

    private static string ReadVideoId(string href)
    {
        try
        {
            var uri = new Uri(href);
            var query = uri.Query.StartsWith('?') ? uri.Query[1..] : uri.Query;
            foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('=', 2);
                if (pair.Length == 2 && string.Equals(pair[0], "v", StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(pair[1]);
            }
        }
        catch
        {
        }
        return "";
    }

    private static string ReadPlaylistId(string href)
    {
        try
        {
            var uri = new Uri(href);
            var query = uri.Query.StartsWith('?') ? uri.Query[1..] : uri.Query;
            foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('=', 2);
                if (pair.Length == 2 && string.Equals(pair[0], "list", StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(pair[1]);
            }
        }
        catch
        {
        }
        return "";
    }
}
