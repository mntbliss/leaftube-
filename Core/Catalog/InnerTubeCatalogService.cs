using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class InnerTubeCatalogService
{
    // Without a radio playlist id, "next" returns only the requested song.
    private const string RadioPlaylistPrefix = "RDAMVM";

    // A channel page does not wait longer than this for what comes from youtube.com.
    private static readonly TimeSpan PublicTimeout = TimeSpan.FromSeconds(3);

    // Every channel has a playlist with all its uploads. Its id is the one of the channel with another start.
    private const string UploadsPrefix = "VLUU";

    private const string HomeUrl = "https://music.youtube.com/";
    // Explore uses the home page that was loaded for home when it is not older than this.
    private static readonly TimeSpan KeepHomeFor = TimeSpan.FromMinutes(20);

    private const string LibraryPlaylistsUrl = "https://music.youtube.com/library/playlists";
    private const int MaxLibraryParts = 20;
    private const int MaxPlaylistParts = 50;

    private readonly InnerTubeClient client;
    private readonly Dictionary<(AccountSession, string, string), Task<CatalogPage>> pageLoads = [];
    private (AccountSession Session, CatalogPage Page, string NextToken, DateTime LoadedUtc)? lastHome;

    public InnerTubeCatalogService(InnerTubeClient client)
    {
        this.client = client;
    }

    // Whether the home page shows its recommendations. Explore then starts with the ones after those.
    public bool IsHomeShown { get; set; } = true;

    // A page that is already on its way is not asked for again, unless it has to be newer than that.
    public async Task<CatalogPage> LoadPageAsync(string url, string searchTab = "all", bool isNewRequest = false)
    {
        url = YoutubeUrlHelper.CanonicalizeHref(url);
        var key = (client.Session, url, searchTab);
        if (!isNewRequest && pageLoads.TryGetValue(key, out var pending)) return await pending;
        var load = RequestPageAsync(url, searchTab);
        pageLoads[key] = load;
        try
        {
            return await load;
        }
        finally
        {
            if (pageLoads.GetValueOrDefault(key) == load) pageLoads.Remove(key);
        }
    }

    private async Task<CatalogPage> RequestPageAsync(string url, string searchTab)
    {
        if (url == AccountInfo.PageWithoutChannel) return new CatalogPage { Kind = "profile", Href = url, RequestedHref = url };
        var section = YoutubeUrlHelper.SectionForUrl(url);
        if (section == "search")
        {
            var query = ReadQuery(url);
            var body = new Dictionary<string, object?> { ["query"] = query };
            var filter = SearchParams(searchTab);
            if (!string.IsNullOrWhiteSpace(filter)) body["params"] = filter;
            using var document = await client.PostAsync("search", body);
            var page = InnerTubeParser.ParseSearch(document, url, searchTab);
            page.RequestedHref = url;
            return page;
        }

        var browseId = BrowseIdFor(url);
        var isChannel = section == "profile" && browseId.StartsWith("UC", StringComparison.Ordinal);
        var session = client.Session;
        var recommendations = section == "explore" && session.IsLoggedIn ? LoadRecommendationsAsync() : null;
        var publicChannel = isChannel ? LoadPublicAsync(browseId) : Task.FromResult<JsonDocument?>(null);
        var publicUploads = isChannel ? LoadPublicAsync(UploadsPrefix + browseId["UC".Length..]) : Task.FromResult<JsonDocument?>(null);
        using var browse = await client.PostAsync("browse", new Dictionary<string, object?> { ["browseId"] = browseId });
        var browsePage = InnerTubeParser.ParseBrowse(browse, url);
        browsePage.RequestedHref = url;
        if (section == "home") lastHome = (session, browsePage, InnerTubeParser.ParseHomeToken(browse), DateTime.UtcNow);
        // YouTube makes its explore page for a country, not for an account. What it recommends to the account goes first.
        if (recommendations is not null) browsePage.Shelves = [.. await recommendations, .. browsePage.Shelves];
        using var channel = await publicChannel;
        if (channel is not null) InnerTubeParser.AddPublicChannelStats(channel, browsePage);
        using var uploads = await publicUploads;
        if (uploads is not null)
        {
            var first = InnerTubeParser.ParseUploads(uploads);
            browsePage.Uploads = first.Cards;
            browsePage.NextToken = first.NextToken;
        }
        return browsePage;
    }

    // Only adds to the page, so the page opens without it when this fails.
    private async Task<List<HomeShelf>> LoadRecommendationsAsync()
    {
        try
        {
            if (lastHome is not { } home || home.Session != client.Session || DateTime.UtcNow - home.LoadedUtc > KeepHomeFor)
            {
                await LoadPageAsync(HomeUrl);
                if (lastHome is not { } loaded) return [];
                home = loaded;
            }
            List<HomeShelf> more = [];
            if (home.NextToken.Length > 0)
            {
                using var document = await client.PostAsync("browse", new Dictionary<string, object?> { ["continuation"] = home.NextToken });
                more = InnerTubeParser.ParseBrowse(document, HomeUrl).Shelves;
            }
            return IsHomeShown && more.Count > 0 ? more : [.. home.Page.Shelves, .. more];
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            ErrorLog.Write("recommendations for explore", exception);
            return [];
        }
    }

    // Only adds to the page, so the page opens without it when this fails.
    private async Task<JsonDocument?> LoadPublicAsync(string browseId)
    {
        try
        {
            using var timeout = new CancellationTokenSource(PublicTimeout);
            return await client.BrowsePublicAsync("browseId", browseId, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            ErrorLog.Write("youtube.com " + browseId, exception);
            return null;
        }
    }

    public async Task<List<CatalogTrack>> LoadRadioQueueAsync(string videoId)
    {
        if (string.IsNullOrWhiteSpace(videoId)) return [];
        using var document = await client.PostAsync("next", new Dictionary<string, object?>
        {
            ["videoId"] = videoId,
            ["playlistId"] = RadioPlaylistPrefix + videoId,
            ["isAudioOnly"] = true,
        });
        return InnerTubeParser.ParseNext(document);
    }

    public async Task<SongSaving?> LoadSongSavingAsync(string videoId)
    {
        using var document = await client.PostAsync("next", new Dictionary<string, object?> { ["videoId"] = videoId, ["isAudioOnly"] = true });
        return InnerTubeParser.ParseSongSaving(document, videoId);
    }

    public async Task<CatalogMore> LoadMoreAsync(string token)
    {
        using var document = await client.PostAsync("browse", new Dictionary<string, object?> { ["continuation"] = token });
        return InnerTubeParser.ParseMore(document);
    }

    public async Task<CatalogMore> LoadMoreUploadsAsync(string token)
    {
        using var document = await client.BrowsePublicAsync("continuation", token);
        return InnerTubeParser.ParseUploads(document);
    }

    // All playlists in the library of the signed-in account, not only the latest ones. Liked music is the first.
    // Also the page they come from, so it does not have to be loaded again when it is opened.
    public async Task<(CatalogPage Page, List<HomeCard> Playlists)> LoadLibraryPlaylistsAsync()
    {
        var page = await LoadPageAsync(LibraryPlaylistsUrl);
        var cards = page.Shelves.SelectMany(shelf => shelf.Cards).ToList();
        var token = page.NextToken;
        for (var part = 0; part < MaxLibraryParts && token.Length > 0; part++)
        {
            var more = await LoadMoreAsync(token);
            cards.AddRange(more.Cards);
            token = more.NextToken;
        }
        return (page, cards.Where(card => card.MediaKind == "playlist").DistinctBy(card => card.Href)
            .OrderByDescending(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == PlaylistService.LikedMusicId).ToList());
    }

    // The songs of a whole playlist. Songs that YouTube only suggests for it have no place in it, so they are left out.
    public async Task<HashSet<string>> LoadPlaylistVideoIdsAsync(string playlistId)
    {
        var page = await LoadPageAsync("https://music.youtube.com/playlist?list=" + playlistId);
        var tracks = page.Tracks.ToList();
        var token = page.NextToken;
        for (var part = 0; part < MaxPlaylistParts && token.Length > 0; part++)
        {
            var more = await LoadMoreAsync(token);
            tracks.AddRange(more.Tracks);
            token = more.NextToken;
        }
        return tracks.Where(track => track.SetVideoId.Length > 0).Select(track => YoutubeUrlHelper.ReadVideoId(track.Href)).ToHashSet();
    }

    public async Task<AccountInfo> LoadAccountAsync()
    {
        using var document = await client.PostAsync("account/account_menu", []);
        return InnerTubeParser.ParseAccount(document);
    }

    private static string BrowseIdFor(string url)
    {
        var uri = new Uri(url);
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path is "" or "/") return "FEmusic_home";
        if (path.StartsWith("/explore", StringComparison.OrdinalIgnoreCase)) return "FEmusic_explore";
        if (path.Equals("/library/songs", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_videos";
        if (path.Equals("/library/albums", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_albums";
        if (path.Equals("/library/artists", StringComparison.OrdinalIgnoreCase)) return "FEmusic_library_corpus_artists";
        if (path.StartsWith("/library", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_playlists";
        var listId = YoutubeUrlHelper.ReadPlaylistId(url);
        if (!string.IsNullOrWhiteSpace(listId))
            return listId.StartsWith("VL", StringComparison.OrdinalIgnoreCase) ? listId : "VL" + listId;
        if (path.StartsWith("/browse/", StringComparison.OrdinalIgnoreCase))
            return path["/browse/".Length..];
        if (path.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase))
            return path["/channel/".Length..];
        return "FEmusic_home";
    }

    private static string ReadQuery(string url)
    {
        try { return Uri.UnescapeDataString(new Uri(url).Query.TrimStart('?').Split('&').Select(part => part.Split('=', 2)).FirstOrDefault(pair => pair.Length == 2 && pair[0] == "q")?[1] ?? ""); }
        catch { return ""; }
    }

    private static string SearchParams(string tab) => tab.ToLowerInvariant() switch
    {
        "songs" => "EgWKAQIIAWoKEAkQBRAKEAMQBA%3D%3D",
        "videos" => "EgWKAQIQAUICCAFqDBAOEAoQAxAEEAkQBQ%3D%3D",
        "albums" => "EgWKAQIYAWoKEAkQBRAKEAMQBA%3D%3D",
        "artists" => "EgWKAQIgAWoKEAkQBRAKEAMQBA%3D%3D",
        _ => "",
    };
}
