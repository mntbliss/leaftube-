using leaftube.Models;

namespace leaftube.Core.Catalog;

internal sealed class InnerTubeCatalogService
{
    // Without a radio playlist id, "next" returns only the requested song.
    private const string RadioPlaylistPrefix = "RDAMVM";

    private readonly InnerTubeClient client;

    public InnerTubeCatalogService(InnerTubeClient client)
    {
        this.client = client;
    }

    public InnerTubeClient Client => client;

    public async Task<CatalogPage> LoadPageAsync(string url, string searchTab = "all")
    {
        url = YoutubeUrlHelper.CanonicalizeHref(url);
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

        using var browse = await client.PostAsync("browse", new Dictionary<string, object?> { ["browseId"] = BrowseIdFor(url) });
        var browsePage = InnerTubeParser.ParseBrowse(browse, url);
        browsePage.RequestedHref = url;
        return browsePage;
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

    private static string BrowseIdFor(string url)
    {
        var uri = new Uri(url);
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path is "" or "/") return "FEmusic_home";
        if (path.StartsWith("/explore", StringComparison.OrdinalIgnoreCase)) return "FEmusic_explore";
        if (path.Equals("/library/songs", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_videos";
        if (path.Equals("/library/albums", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_albums";
        if (path.Equals("/library/artists", StringComparison.OrdinalIgnoreCase)) return "FEmusic_liked_artists";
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
