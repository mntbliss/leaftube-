using System.Text.Json;
using leaftube.Models;

namespace leaftube.Core.Catalog;

internal static class InnerTubeParser
{
    public static CatalogPage ParseSearch(JsonDocument document, string url, string tab)
    {
        var page = NewPage("search", url);
        page.Title = ReadQuery(url);
        var sections = SearchSections(document.RootElement);
        foreach (var section in sections)
        {
            if (section.TryGetProperty("musicCardShelfRenderer", out var cardShelf))
            {
                var card = ReadCardShelf(cardShelf);
                if (card is not null)
                    page.Shelves.Add(new HomeShelf { Title = "top result", Cards = [card] });
            }

            foreach (var item in SectionItems(section))
            {
                var card = ReadListOrRow(item);
                if (card is null) continue;
                // Filtered responses are already filtered by YouTube and leave the type out of the subtitle.
                card.MediaKind = MediaKindForTab(tab) ?? card.MediaKind;
                AddCard(page, ShelfTitleFor(card), card);
            }
        }

        page.Tabs =
        [
            new CatalogTab { Title = "all", Selected = string.Equals(tab, "all", StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = "songs", Selected = string.Equals(tab, "songs", StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = "videos", Selected = string.Equals(tab, "videos", StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = "albums", Selected = string.Equals(tab, "albums", StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = "artists", Selected = string.Equals(tab, "artists", StringComparison.OrdinalIgnoreCase) },
        ];
        return page;
    }

    public static CatalogPage ParseBrowse(JsonDocument document, string url)
    {
        var section = YoutubeUrlHelper.SectionForUrl(url);
        var kind = section is "home" or "explore" or "library" or "profile" ? section : "detail";
        var page = NewPage(kind, url);
        ReadHeader(document.RootElement, page);

        foreach (var node in Walk(document.RootElement))
        {
            if (node.ValueKind != JsonValueKind.Object) continue;
            if (node.TryGetProperty("musicCarouselShelfRenderer", out var carousel))
                AddShelf(page, ReadText(carousel, "header", "musicCarouselShelfBasicHeaderRenderer", "title"), ReadCards(carousel));
            else if (node.TryGetProperty("musicPlaylistShelfRenderer", out var shelf)
                || node.TryGetProperty("musicShelfRenderer", out shelf))
            {
                var title = ReadText(shelf, "title");
                var cards = ReadCards(shelf);
                if (kind == "detail")
                {
                    foreach (var card in cards.Where(card => YoutubeUrlHelper.IsWatchUrl(card.Href)))
                        page.Tracks.Add(ToTrack(card));
                }
                else
                    AddShelf(page, title, cards);
            }
            else if (node.TryGetProperty("gridRenderer", out var grid))
                AddShelf(page, ReadText(grid, "header", "gridHeaderRenderer", "title"), ReadCards(grid));
        }

        if (page.Tracks.Count == 0 && kind == "detail")
        {
            foreach (var card in page.Shelves.SelectMany(shelf => shelf.Cards).Where(card => YoutubeUrlHelper.IsWatchUrl(card.Href)))
                page.Tracks.Add(ToTrack(card));
        }

        if (string.IsNullOrWhiteSpace(page.Title))
            page.Title = kind;
        return page;
    }

    public static List<CatalogTrack> ParseNext(JsonDocument document)
    {
        var tracks = new List<CatalogTrack>();
        foreach (var item in QueueItems(document.RootElement))
        {
            // Songs with a video version are wrapped; the primary renderer is the one that plays.
            if (!TryPath(item, out var renderer, "playlistPanelVideoRenderer")
                && !TryPath(item, out renderer, "playlistPanelVideoWrapperRenderer", "primaryRenderer", "playlistPanelVideoRenderer"))
                continue;
            var videoId = ReadString(renderer, "videoId");
            var title = ReadText(renderer, "title");
            if (string.IsNullOrWhiteSpace(videoId) || string.IsNullOrWhiteSpace(title)) continue;
            tracks.Add(new CatalogTrack
            {
                Title = title,
                Subtitle = ReadText(renderer, "shortBylineText"),
                ThumbnailUrl = ReadThumb(renderer),
                Href = "https://music.youtube.com/watch?v=" + videoId,
                Duration = ReadText(renderer, "lengthText"),
            });
        }
        return tracks;
    }

    public static List<PlaylistOption> ParsePlaylistOptions(JsonDocument document)
    {
        var options = new List<PlaylistOption>();
        foreach (var node in Walk(document.RootElement))
        {
            if (!TryPath(node, out var option, "playlistAddToOptionRenderer")) continue;
            var id = ReadString(option, "playlistId");
            if (id.Length == 0 || options.Exists(existing => existing.Id == id)) continue;
            options.Add(new PlaylistOption(id, ReadText(option, "title"), ReadString(option, "containsSelectedVideos") == "ALL"));
        }
        return options;
    }

    private static IEnumerable<JsonElement> QueueItems(JsonElement root)
    {
        foreach (var node in Walk(root))
        {
            if (TryPath(node, out var contents, "playlistPanelRenderer", "contents") && contents.ValueKind == JsonValueKind.Array)
                return contents.EnumerateArray();
        }
        return [];
    }

    private static CatalogPage NewPage(string kind, string url) => new()
    {
        Kind = kind,
        Href = url,
        RequestedHref = url,
    };

    private static List<JsonElement> SearchSections(JsonElement root)
    {
        if (TryPath(root, out var sections, "contents", "tabbedSearchResultsRenderer", "tabs")
            && sections.ValueKind == JsonValueKind.Array
            && sections.GetArrayLength() > 0
            && TryPath(sections[0], out var contents, "tabRenderer", "content", "sectionListRenderer", "contents")
            && contents.ValueKind == JsonValueKind.Array)
            return contents.EnumerateArray().ToList();
        return [];
    }

    private static IEnumerable<JsonElement> SectionItems(JsonElement section)
    {
        if (section.TryGetProperty("musicShelfRenderer", out var shelf) && shelf.TryGetProperty("contents", out var shelfContents))
            return shelfContents.EnumerateArray();
        if (section.TryGetProperty("itemSectionRenderer", out var items) && items.TryGetProperty("contents", out var itemContents))
            return itemContents.EnumerateArray();
        if (section.TryGetProperty("musicCardShelfRenderer", out var card) && card.TryGetProperty("contents", out var cardContents))
            return cardContents.EnumerateArray();
        return [];
    }

    private static void ReadHeader(JsonElement root, CatalogPage page)
    {
        foreach (var node in Walk(root))
        {
            if (node.ValueKind != JsonValueKind.Object) continue;
            JsonElement header = default;
            if (node.TryGetProperty("musicResponsiveHeaderRenderer", out header)
                || node.TryGetProperty("musicDetailHeaderRenderer", out header)
                || node.TryGetProperty("musicEditablePlaylistDetailHeaderRenderer", out header)
                || node.TryGetProperty("musicImmersiveHeaderRenderer", out header)
                || node.TryGetProperty("musicVisualHeaderRenderer", out header))
            {
                if (string.IsNullOrWhiteSpace(page.Title))
                    page.Title = ReadText(header, "title");
                if (string.IsNullOrWhiteSpace(page.Subtitle))
                    page.Subtitle = ReadText(header, "subtitle") is { Length: > 0 } subtitle ? subtitle : ReadText(header, "straplineTextOne");
                if (string.IsNullOrWhiteSpace(page.ThumbnailUrl))
                    page.ThumbnailUrl = ReadThumb(header);
                if (string.IsNullOrWhiteSpace(page.AvatarUrl))
                    page.AvatarUrl = page.ThumbnailUrl;
                ReadHeaderButtons(header, page);
            }
        }
    }

    private static void ReadHeaderButtons(JsonElement header, CatalogPage page)
    {
        foreach (var node in Walk(header))
        {
            // Saving and liking a playlist is the same thing on YouTube Music.
            if (TryPath(node, out var toggle, "toggleButtonRenderer")
                && ReadString(toggle, "defaultIcon", "iconType") == "BOOKMARK_BORDER"
                && IsTrue(toggle, "isToggled"))
                page.IsSaved = page.IsLiked = true;
            if (TryPath(node, out var subscribe, "subscribeButtonRenderer") && IsTrue(subscribe, "subscribed"))
                page.IsSubscribed = true;
        }
    }

    private static bool IsTrue(JsonElement node, string name) =>
        TryPath(node, out var value, name) && value.ValueKind == JsonValueKind.True;

    private static List<HomeCard> ReadCards(JsonElement shelf)
    {
        var cards = new List<HomeCard>();
        if (!shelf.TryGetProperty("contents", out var contents) && !shelf.TryGetProperty("items", out contents))
            return cards;
        foreach (var item in contents.EnumerateArray())
        {
            var card = ReadListOrRow(item);
            if (card is not null) cards.Add(card);
        }
        return cards;
    }

    private static HomeCard? ReadListOrRow(JsonElement item)
    {
        if (item.TryGetProperty("musicResponsiveListItemRenderer", out var list))
            return ReadListItem(list);
        if (item.TryGetProperty("musicTwoRowItemRenderer", out var row))
            return ReadTwoRow(row);
        return null;
    }

    private static HomeCard? ReadCardShelf(JsonElement shelf)
    {
        var title = ReadText(shelf, "title");
        if (string.IsNullOrWhiteSpace(title)) return null;
        var videoId = ReadString(shelf, "onTap", "watchEndpoint", "videoId");
        var browseId = ReadString(shelf, "onTap", "browseEndpoint", "browseId");
        if (string.IsNullOrWhiteSpace(browseId))
            browseId = ReadString(shelf, "title", "runs", "0", "navigationEndpoint", "browseEndpoint", "browseId");
        return new HomeCard
        {
            Title = title,
            Subtitle = ReadText(shelf, "subtitle"),
            ThumbnailUrl = ReadThumb(shelf),
            Href = HrefFor(videoId, browseId, ReadString(shelf, "onTap", "watchEndpoint", "playlistId")),
            VideoId = videoId,
            MediaKind = MediaKindFor(videoId, browseId, ReadText(shelf, "subtitle")),
        };
    }

    private static HomeCard? ReadListItem(JsonElement item)
    {
        var title = FlexText(item, 0);
        if (string.IsNullOrWhiteSpace(title)) return null;
        var videoId = ReadString(item, "playlistItemData", "videoId");
        if (string.IsNullOrWhiteSpace(videoId))
            videoId = ReadString(item, "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "videoId");
        var browseId = ReadString(item, "navigationEndpoint", "browseEndpoint", "browseId");
        var playlistId = ReadString(item, "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "playlistId");
        var subtitle = FlexText(item, 1);
        return new HomeCard
        {
            Title = title,
            Subtitle = subtitle,
            ThumbnailUrl = ReadThumb(item),
            Href = HrefFor(videoId, browseId, playlistId),
            VideoId = videoId,
            MediaKind = MediaKindFor(videoId, browseId, subtitle),
            ChannelHref = ChannelHref(item),
        };
    }

    private static HomeCard? ReadTwoRow(JsonElement item)
    {
        var title = ReadText(item, "title");
        if (string.IsNullOrWhiteSpace(title)) return null;
        var videoId = ReadString(item, "navigationEndpoint", "watchEndpoint", "videoId");
        var browseId = ReadString(item, "navigationEndpoint", "browseEndpoint", "browseId");
        var playlistId = ReadString(item, "navigationEndpoint", "watchEndpoint", "playlistId");
        var subtitle = ReadText(item, "subtitle");
        return new HomeCard
        {
            Title = title,
            Subtitle = subtitle,
            ThumbnailUrl = ReadThumb(item),
            Href = HrefFor(videoId, browseId, playlistId),
            VideoId = videoId,
            MediaKind = MediaKindFor(videoId, browseId, subtitle),
        };
    }

    private static void AddCard(CatalogPage page, string shelfTitle, HomeCard card)
    {
        var shelf = page.Shelves.FirstOrDefault(existing => string.Equals(existing.Title, shelfTitle, StringComparison.OrdinalIgnoreCase));
        if (shelf is null)
        {
            shelf = new HomeShelf { Title = shelfTitle };
            page.Shelves.Add(shelf);
        }
        if (shelf.Cards.Any(existing => string.Equals(existing.Href, card.Href, StringComparison.OrdinalIgnoreCase) && string.Equals(existing.Title, card.Title, StringComparison.OrdinalIgnoreCase)))
            return;
        shelf.Cards.Add(card);
        if (YoutubeUrlHelper.IsWatchUrl(card.Href))
            page.Tracks.Add(ToTrack(card));
    }

    private static void AddShelf(CatalogPage page, string title, List<HomeCard> cards)
    {
        if (cards.Count == 0) return;
        page.Shelves.Add(new HomeShelf { Title = string.IsNullOrWhiteSpace(title) ? "results" : title, Cards = cards });
    }

    private static CatalogTrack ToTrack(HomeCard card) => new()
    {
        Title = card.Title,
        Subtitle = card.Subtitle,
        ThumbnailUrl = card.ThumbnailUrl,
        Href = card.Href,
        ChannelHref = card.ChannelHref,
    };

    private static string ShelfTitleFor(HomeCard card) => card.MediaKind switch
    {
        "song" => "songs",
        "video" => "videos",
        "album" => "albums",
        "artist" => "artists",
        "playlist" => "playlists",
        _ => "results",
    };

    private static string? MediaKindForTab(string tab) => tab.ToLowerInvariant() switch
    {
        "songs" => "song",
        "videos" => "video",
        "albums" => "album",
        "artists" => "artist",
        _ => null,
    };

    private static string MediaKindFor(string videoId, string browseId, string subtitle)
    {
        if (!string.IsNullOrWhiteSpace(browseId))
        {
            if (browseId.StartsWith("MPRE", StringComparison.OrdinalIgnoreCase)) return "album";
            if (browseId.StartsWith("UC", StringComparison.OrdinalIgnoreCase) || browseId.StartsWith("MPLA", StringComparison.OrdinalIgnoreCase)) return "artist";
            if (browseId.StartsWith("VL", StringComparison.OrdinalIgnoreCase) || browseId.StartsWith("RD", StringComparison.OrdinalIgnoreCase)) return "playlist";
        }
        if (subtitle.StartsWith("Song", StringComparison.OrdinalIgnoreCase)) return "song";
        if (subtitle.StartsWith("Video", StringComparison.OrdinalIgnoreCase)) return "video";
        if (subtitle.StartsWith("Album", StringComparison.OrdinalIgnoreCase) || subtitle.StartsWith("Single", StringComparison.OrdinalIgnoreCase) || subtitle.StartsWith("EP", StringComparison.OrdinalIgnoreCase)) return "album";
        if (subtitle.StartsWith("Artist", StringComparison.OrdinalIgnoreCase)) return "artist";
        if (subtitle.StartsWith("Playlist", StringComparison.OrdinalIgnoreCase)) return "playlist";
        return string.IsNullOrWhiteSpace(videoId) ? "" : "song";
    }

    private static string HrefFor(string videoId, string browseId, string playlistId)
    {
        if (!string.IsNullOrWhiteSpace(videoId))
        {
            var href = "https://music.youtube.com/watch?v=" + videoId;
            if (!string.IsNullOrWhiteSpace(playlistId)) href += "&list=" + playlistId;
            return href;
        }
        if (string.IsNullOrWhiteSpace(browseId)) return "";
        if (browseId.StartsWith("VL", StringComparison.OrdinalIgnoreCase))
            return "https://music.youtube.com/playlist?list=" + browseId[2..];
        return "https://music.youtube.com/browse/" + browseId;
    }

    private static string ChannelHref(JsonElement item)
    {
        foreach (var node in Walk(item))
        {
            if (node.ValueKind != JsonValueKind.Object) continue;
            var browseId = ReadString(node, "navigationEndpoint", "browseEndpoint", "browseId");
            if (browseId.StartsWith("UC", StringComparison.OrdinalIgnoreCase))
                return "https://music.youtube.com/browse/" + browseId;
        }
        return "";
    }

    private static string FlexText(JsonElement item, int index)
    {
        if (!item.TryGetProperty("flexColumns", out var columns) || columns.GetArrayLength() <= index)
            return "";
        return ReadText(columns[index], "musicResponsiveListItemFlexColumnRenderer", "text");
    }

    private static string ReadThumb(JsonElement node)
    {
        foreach (var candidate in Walk(node))
        {
            if (candidate.ValueKind != JsonValueKind.Object || !candidate.TryGetProperty("thumbnails", out var thumbs) || thumbs.ValueKind != JsonValueKind.Array || thumbs.GetArrayLength() == 0)
                continue;
            var url = thumbs[thumbs.GetArrayLength() - 1].TryGetProperty("url", out var urlNode) ? urlNode.GetString() ?? "" : "";
            if (!string.IsNullOrWhiteSpace(url))
                return ThumbnailHelper.KeepOriginal(url);
        }
        return "";
    }

    private static string ReadText(JsonElement node, params string[] path)
    {
        if (!TryPath(node, out var current, path)) return "";
        if (current.ValueKind == JsonValueKind.String) return current.GetString() ?? "";
        if (current.ValueKind != JsonValueKind.Object) return "";
        if (current.TryGetProperty("simpleText", out var simple)) return simple.GetString() ?? "";
        if (current.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array)
            return string.Concat(runs.EnumerateArray().Select(run => run.TryGetProperty("text", out var text) ? text.GetString() : ""));
        return "";
    }

    private static string ReadString(JsonElement node, params string[] path)
    {
        if (!TryPath(node, out var current, path)) return "";
        return current.ValueKind == JsonValueKind.String ? current.GetString() ?? "" : "";
    }

    private static bool TryPath(JsonElement node, out JsonElement current, params string[] path)
    {
        current = node;
        foreach (var part in path)
        {
            if (int.TryParse(part, out var index))
            {
                if (current.ValueKind != JsonValueKind.Array || current.GetArrayLength() <= index) return false;
                current = current[index];
                continue;
            }
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current))
                return false;
        }
        return true;
    }

    private static IEnumerable<JsonElement> Walk(JsonElement node)
    {
        yield return node;
        if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in node.EnumerateObject())
            {
                foreach (var child in Walk(property.Value))
                    yield return child;
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray())
            {
                foreach (var child in Walk(item))
                    yield return child;
            }
        }
    }

    private static string ReadQuery(string url)
    {
        try { return new Uri(url).Query; }
        catch { return url; }
    }
}
