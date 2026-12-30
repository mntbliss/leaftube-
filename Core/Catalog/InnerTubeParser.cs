using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace leaftube.Core.Catalog;

internal static class InnerTubeParser
{
    // One search brings up to 60 Shorts. More than this would hide the normal videos.
    private const int MaxShorts = 10;
    private const string TopResult = "top result";

    public static CatalogPage ParseSearch(JsonDocument document, string url, string tab)
    {
        var page = NewPage(PageKind.Search, url);
        page.Title = ReadQuery(url);
        var sections = SearchSections(document.RootElement);
        foreach (var section in sections)
        {
            if (section.TryGetProperty("musicCardShelfRenderer", out var cardShelf))
            {
                var card = ReadCardShelf(cardShelf);
                if (card is not null)
                    page.Shelves.Add(new HomeShelf { Title = TopResult, Cards = [card] });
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
            new CatalogTab { Title = PageTab.All, Selected = string.Equals(tab, PageTab.All, StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = PageTab.Songs, Selected = string.Equals(tab, PageTab.Songs, StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = PageTab.Videos, Selected = string.Equals(tab, PageTab.Videos, StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = PageTab.Albums, Selected = string.Equals(tab, PageTab.Albums, StringComparison.OrdinalIgnoreCase) },
            new CatalogTab { Title = PageTab.Artists, Selected = string.Equals(tab, PageTab.Artists, StringComparison.OrdinalIgnoreCase) },
        ];
        return page;
    }

    public static CatalogPage ParseBrowse(JsonDocument document, string url)
    {
        var section = YoutubeUrlHelper.SectionForUrl(url);
        var kind = section is PageKind.Home or PageKind.Explore or PageKind.Library or PageKind.Profile ? section : PageKind.Detail;
        var page = NewPage(kind, url);
        ReadHeader(document.RootElement, page);
        if (page.Kind == PageKind.Profile) ReadChannelStats(document.RootElement, page);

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
                if (page.NextToken.Length == 0) page.NextToken = ReadNextToken(shelf);
                if (kind == PageKind.Detail)
                {
                    page.Tracks.AddRange(ToTracks(cards));
                }
                else
                    AddShelf(page, title, cards);
            }
            else if (node.TryGetProperty("gridRenderer", out var grid))
            {
                if (page.NextToken.Length == 0) page.NextToken = ReadNextToken(grid);
                AddShelf(page, ReadText(grid, "header", "gridHeaderRenderer", "title"), ReadCards(grid));
            }
        }
        // Only these pages show everything. On the others a shelf is a short preview.
        if (kind is not (PageKind.Detail or PageKind.Library)) page.NextToken = "";

        if (page.Tracks.Count == 0 && kind == PageKind.Detail)
        {
            page.Tracks.AddRange(ToTracks(page.Shelves.SelectMany(shelf => shelf.Cards)));
        }

        if (string.IsNullOrWhiteSpace(page.Title))
            page.Title = kind;
        return page;
    }

    public static CatalogMore ParseMore(JsonDocument document)
    {
        foreach (var node in Walk(document.RootElement))
        {
            if (TryPath(node, out var added, "appendContinuationItemsAction")
                || TryPath(node, out added, "musicPlaylistShelfContinuation")
                || TryPath(node, out added, "musicShelfContinuation")
                || TryPath(node, out added, "gridContinuation"))
            {
                var cards = ReadCards(added);
                return new CatalogMore(cards, ToTracks(cards).ToList(), ReadNextToken(added));
            }
        }
        return new CatalogMore([], [], "");
    }

    // The uploads playlist of a channel on youtube.com, which looks different from the pages of YouTube Music.
    public static CatalogMore ParseUploads(JsonDocument document)
    {
        var cards = new List<HomeCard>();
        var nextToken = "";
        foreach (var node in Walk(document.RootElement))
        {
            if (TryPath(node, out var more, "continuationItemViewModel"))
                nextToken = Walk(more).Select(inner => ReadString(inner, "continuationCommand", "token")).FirstOrDefault(token => token.Length > 0) ?? "";
            if (ReadUpload(node) is { } card) cards.Add(card);
        }
        return new CatalogMore(cards, [], nextToken);
    }

    // YouTube Music finds only music. The search of youtube.com also finds all other videos and Shorts, and fits better, so it goes first.
    public static void AddPublicVideos(JsonDocument document, CatalogPage page, int limit)
    {
        var cards = new List<HomeCard>();
        var shortCount = 0;
        foreach (var node in Walk(document.RootElement))
        {
            var card = ReadVideo(node) ?? ReadUpload(node);
            if (card is null && shortCount < MaxShorts && ReadShort(node) is { } found)
            {
                card = found;
                shortCount++;
            }
            if (card is not null && !cards.Exists(existing => existing.VideoId == card.VideoId)) cards.Add(card);
            if (cards.Count == limit) break;
        }
        if (cards.Count == 0) return;

        var shelf = page.Shelves.Find(existing => existing.Title == PageTab.Videos);
        if (shelf is null) page.Shelves.Add(shelf = new HomeShelf { Title = PageTab.Videos });
        shelf.Cards = [.. cards, .. shelf.Cards.Where(card => !cards.Exists(existing => existing.VideoId == card.VideoId))];
        page.Tracks.AddRange(ToTracks(cards));
    }

    // For a video that is not music, YouTube Music puts something else at the top. The first video goes there when only it has all words of the search.
    public static void FixTopResult(CatalogPage page, string query)
    {
        var words = ReadWords(query);
        var video = page.Shelves.Find(shelf => shelf.Title == PageTab.Videos)?.Cards.FirstOrDefault();
        if (words.Count == 0 || video is null || !HasWords(video)) return;
        var top = page.Shelves.Find(shelf => shelf.Title == TopResult);
        if (top is null) page.Shelves.Insert(0, new HomeShelf { Title = TopResult, Cards = [video] });
        else if (!top.Cards.Exists(HasWords)) top.Cards = [video];

        bool HasWords(HomeCard card) => words.IsSubsetOf(ReadWords(card.Title + " " + card.Subtitle));
    }

    // "Don't" and "dont" are the same word.
    private static HashSet<string> ReadWords(string text) =>
        Regex.Matches(text.Replace("'", "").Replace("’", "").ToLowerInvariant(), @"\w+").Select(match => match.Value).ToHashSet();

    private static HomeCard? ReadUpload(JsonElement node)
    {
        if (!TryPath(node, out var video, "lockupViewModel") || ReadString(video, "contentType") != "LOCKUP_CONTENT_TYPE_VIDEO") return null;
        return PublicCard(
            ReadString(video, "contentId"),
            ReadString(video, "metadata", "lockupMetadataViewModel", "title", "content"),
            ReadString(video, "metadata", "lockupMetadataViewModel", "metadata", "contentMetadataViewModel", "metadataRows", "0", "metadataParts", "0", "text", "content"),
            ReadString(video, "metadata", "lockupMetadataViewModel", "metadata", "contentMetadataViewModel", "metadataRows", "1", "metadataParts", "0", "text", "content"));
    }

    private static HomeCard? ReadVideo(JsonElement node)
    {
        if (!TryPath(node, out var video, "videoRenderer")) return null;
        var card = PublicCard(ReadString(video, "videoId"), ReadText(video, "title"), ReadText(video, "ownerText"), ReadText(video, "shortViewCountText"), ReadText(video, "lengthText"));
        var channelId = ReadString(video, "ownerText", "runs", "0", "navigationEndpoint", "browseEndpoint", "browseId");
        if (card is not null && channelId.Length > 0) card.ChannelHref = MusicUrl.Browse + channelId;
        return card;
    }

    private static HomeCard? ReadShort(JsonElement node)
    {
        if (!TryPath(node, out var video, "shortsLockupViewModel")) return null;
        return PublicCard(
            ReadString(video, "onTap", "innertubeCommand", "reelWatchEndpoint", "videoId"),
            ReadString(video, "overlayMetadata", "primaryText", "content"),
            ReadString(video, "overlayMetadata", "secondRow", "metadataParts", "0", "text", "content"));
    }

    private static HomeCard? PublicCard(string videoId, string title, params string[] details)
    {
        if (videoId.Length == 0 || title.Length == 0) return null;
        return new HomeCard
        {
            Title = title,
            Subtitle = string.Join(" • ", details.Where(detail => detail.Length > 0)),
            ThumbnailUrl = "https://i.ytimg.com/vi/" + videoId + "/hqdefault.jpg",
            Href = MusicUrl.Watch + videoId,
            VideoId = videoId,
            MediaKind = CardKind.Video,
        };
    }

    // YouTube has two ways to say that a list goes on: an extra last item, or a value next to the items.
    private static string ReadNextToken(JsonElement list)
    {
        if (ReadString(list, "continuations", "0", "nextContinuationData", "continuation") is { Length: > 0 } token) return token;
        if (!TryItems(list, out var items) || items.GetArrayLength() == 0) return "";
        if (!TryPath(items[items.GetArrayLength() - 1], out var last, "continuationItemRenderer")) return "";
        return Walk(last).Select(node => ReadString(node, "continuationCommand", "token")).FirstOrDefault(found => found.Length > 0) ?? "";
    }

    private static bool TryItems(JsonElement list, out JsonElement items) =>
        (TryPath(list, out items, "contents") || TryPath(list, out items, "items") || TryPath(list, out items, "continuationItems"))
        && items.ValueKind == JsonValueKind.Array;

    public static IEnumerable<CatalogTrack> ToTracks(IEnumerable<HomeCard> cards) =>
        cards.Where(card => YoutubeUrlHelper.IsWatchUrl(card.Href)).Select(ToTrack);

    // What YouTube says when it does not change a playlist, for example that the song is already there.
    public static string ParseRefusal(JsonDocument document)
    {
        foreach (var node in Walk(document.RootElement))
        {
            if (TryPath(node, out var messages, "dialogMessages") && messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 0)
                return ReadText(messages[0]);
            if (ReadText(node, "responseText") is { Length: > 0 } text) return text;
        }
        return "";
    }

    // The place that a song got when it was added to a playlist.
    public static string ParseAddedPlace(JsonDocument document)
    {
        foreach (var node in Walk(document.RootElement))
            if (TryPath(node, out var added, "playlistEditVideoAddedResultData")) return ReadString(added, "setVideoId");
        return "";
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
                Href = MusicUrl.Watch + videoId,
                Duration = ReadText(renderer, "lengthText"),
                IsSavedSong = ReadSaving(renderer)?.IsSaved,
                Artists = ReadArtists(renderer),
            });
        }
        return tracks;
    }

    public static SongState ParseSongState(JsonDocument document, string videoId)
    {
        foreach (var node in Walk(document.RootElement))
        {
            if (TryPath(node, out var song, "playlistPanelVideoRenderer") && ReadString(song, "videoId") == videoId)
                return new SongState(ReadLikeButton(document, videoId) ?? ReadLike(song), ReadSaving(song), ReadArtists(song));
        }
        return new SongState(null, null, []);
    }

    // The line below a song is like "Luis Fonsi & Daddy Yankee • 9.2B views". The artists are what comes before the first dot.
    private static List<ArtistLink> ReadArtists(JsonElement song)
    {
        var artists = new List<ArtistLink>();
        if (!TryPath(song, out var runs, "longBylineText", "runs") || runs.ValueKind != JsonValueKind.Array) return artists;
        foreach (var run in runs.EnumerateArray())
        {
            var text = ReadString(run, "text").Trim();
            if (text == "•") break;
            if (text is "" or "&" or "," or "and") continue;
            var id = ReadString(run, "navigationEndpoint", "browseEndpoint", "browseId");
            artists.Add(new ArtistLink(text, id.StartsWith("UC", StringComparison.Ordinal) ? id : ""));
        }
        return artists;
    }

    // The like button of the player says it directly.
    private static bool? ReadLikeButton(JsonDocument document, string videoId)
    {
        foreach (var node in Walk(document.RootElement))
        {
            if (!TryPath(node, out var button, "likeButtonRenderer") || ReadString(button, "target", "videoId") != videoId) continue;
            var status = ReadString(button, "likeStatus");
            if (status.Length > 0) return status == "LIKE";
        }
        return null;
    }

    // The menu says what a click on its like would send, which is the opposite of how it is now.
    private static bool? ReadLike(JsonElement song)
    {
        if (!TryPath(song, out var menu, "menu")) return null;
        foreach (var item in Walk(menu))
        {
            if (!TryPath(item, out var toggle, "toggleMenuServiceItemRenderer")) continue;
            var next = ReadString(toggle, "defaultServiceEndpoint", "likeEndpoint", "status");
            if (next is "LIKE" or "INDIFFERENT") return next == "INDIFFERENT" || IsTrue(toggle, "isToggled");
        }
        return null;
    }

    // From the menu of a song in a list.
    private static SongSaving? ReadSaving(JsonElement song)
    {
        if (!TryPath(song, out var menu, "menu")) return null;
        foreach (var item in Walk(menu))
        {
            if (!TryPath(item, out var toggle, "toggleMenuServiceItemRenderer")) continue;
            // The menu also has a like and a pin, which look the same except for the icon.
            bool? isRemoving = ReadString(toggle, "defaultIcon", "iconType") switch
            {
                "LIBRARY_ADD" or "BOOKMARK_BORDER" => false,
                "LIBRARY_REMOVE" or "LIBRARY_SAVED" or "BOOKMARK" => true,
                _ => null,
            };
            var token = ReadString(toggle, "defaultServiceEndpoint", "feedbackEndpoint", "feedbackToken");
            var otherToken = ReadString(toggle, "toggledServiceEndpoint", "feedbackEndpoint", "feedbackToken");
            if (isRemoving is null || token.Length == 0 || otherToken.Length == 0) continue;
            // A saved song can still have the icon for saving. Then only the toggle tells that it is saved.
            return isRemoving.Value ? new SongSaving(true, otherToken, token) : new SongSaving(IsTrue(toggle, "isToggled"), token, otherToken);
        }
        return null;
    }

    // Leads to the second part of the home page.
    public static string ParseHomeToken(JsonDocument document) =>
        Walk(document.RootElement).Select(node => TryPath(node, out var list, "sectionListRenderer") ? ReadNextToken(list) : "").FirstOrDefault(token => token.Length > 0) ?? "";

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

    public static AccountInfo ParseAccount(JsonDocument document)
    {
        var account = AccountInfo.None;
        foreach (var node in Walk(document.RootElement))
        {
            if (TryPath(node, out var header, "activeAccountHeaderRenderer"))
                account = account with
                {
                    Name = ReadText(header, "accountName").Trim(),
                    Handle = ReadText(header, "channelHandle").Trim(),
                    AvatarUrl = TryPath(header, out var photo, "accountPhoto") ? ReadThumb(photo) : "",
                };
            // The "your channel" line of the account menu. It is the only one that opens a channel.
            else if (account.ChannelId.Length == 0 && ReadString(node, "browseEndpoint", "browseId") is var id && id.StartsWith("UC", StringComparison.Ordinal))
                account = account with { ChannelId = id };
        }
        return account;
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

    // The numbers a channel page can show, in this order.
    private static readonly string[] StatLabels = ["subscriber", "subscribers", "monthly audience", "monthly listeners", "video", "videos", "view", "views"];

    // Subscribers, listeners and views, as far as YouTube Music shows them for this channel.
    private static void ReadChannelStats(JsonElement root, CatalogPage page)
    {
        foreach (var node in Walk(root))
        {
            if (TryPath(node, out var subscribe, "subscribeButtonRenderer")) AddStat(page, ReadText(subscribe, "longSubscriberCountText"));
            AddStat(page, ReadText(node, "monthlyListenerCount"));
            if (TryPath(node, out var about, "musicDescriptionShelfRenderer")) AddStat(page, ReadText(about, "subheader"));
        }
    }

    // The header of the channel on youtube.com, which also has the number of videos.
    public static void AddPublicChannelStats(JsonDocument document, CatalogPage page)
    {
        if (!TryPath(document.RootElement, out var header, "header")) return;
        foreach (var node in Walk(header))
        {
            if (!TryPath(node, out var parts, "metadataParts") || parts.ValueKind != JsonValueKind.Array) continue;
            foreach (var part in parts.EnumerateArray())
                AddStat(page, ReadString(part, "text", "content"));
        }
    }

    // Only "<number> <what>" with a known "what", each of them once.
    private static void AddStat(CatalogPage page, string text)
    {
        var parts = text.Split(' ', 2);
        if (parts.Length < 2 || !char.IsDigit(parts[0].FirstOrDefault())) return;
        var label = parts[1].ToLowerInvariant();
        if (!StatLabels.Contains(label) || page.Stats.Any(stat => stat.EndsWith(" " + label, StringComparison.Ordinal))) return;
        page.Stats.Add(ShortNumber(parts[0]) + " " + label);
        page.Stats.Sort(CompareStats);
    }

    private static int CompareStats(string first, string second) => StatOrder(first).CompareTo(StatOrder(second));

    private static int StatOrder(string stat) => Array.IndexOf(StatLabels, stat.Split(' ', 2)[1]);

    // Views come in full, like 5,229,290,576. The other numbers are short already.
    private static string ShortNumber(string number)
    {
        if (!long.TryParse(number, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var value)) return number;
        return value switch
        {
            >= 1_000_000_000 => (value / 1e9).ToString("0.#", CultureInfo.InvariantCulture) + "B",
            >= 1_000_000 => (value / 1e6).ToString("0.#", CultureInfo.InvariantCulture) + "M",
            >= 10_000 => (value / 1e3).ToString("0.#", CultureInfo.InvariantCulture) + "K",
            _ => number,
        };
    }

    private static void ReadHeader(JsonElement root, CatalogPage page)
    {
        foreach (var node in Walk(root))
        {
            if (node.ValueKind != JsonValueKind.Object) continue;
            if (node.TryGetProperty("musicEditablePlaylistDetailHeaderRenderer", out _)) page.IsOwnPlaylist = true;
            if (TryPath(node, out var edit, "musicPlaylistEditHeaderRenderer")) page.Privacy = ReadString(edit, "privacy");
            JsonElement header;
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
                // Channels of people have both a banner and a picture. Artists have only the banner.
                if (TryPath(header, out var picture, "foregroundThumbnail"))
                {
                    page.AvatarUrl = ReadThumb(picture);
                    page.BannerUrl = TryPath(header, out var banner, "thumbnail") ? ReadThumb(banner) : "";
                }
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
            // An album page has its own id. The playlist id that saves it is only in its buttons.
            if (page.PlaylistId.Length == 0)
                page.PlaylistId = ReadString(node, "likeEndpoint", "target", "playlistId");
            if (page.PlaylistId.Length == 0 && ReadString(node, "watchEndpoint", "playlistId") is var album && album.StartsWith("OLAK", StringComparison.Ordinal))
                page.PlaylistId = album;
            if (TryPath(node, out var subscribe, "subscribeButtonRenderer"))
            {
                page.ChannelId = ReadString(subscribe, "channelId");
                page.IsSubscribed = IsTrue(subscribe, "subscribed");
            }
        }
    }

    private static bool IsTrue(JsonElement node, string name) =>
        TryPath(node, out var value, name) && value.ValueKind == JsonValueKind.True;

    private static List<HomeCard> ReadCards(JsonElement shelf)
    {
        var cards = new List<HomeCard>();
        if (!TryItems(shelf, out var contents)) return cards;
        foreach (var item in contents.EnumerateArray())
        {
            var card = ReadListOrRow(item);
            if (card is null) continue;
            if (card.Href.Length == 0) card.MediaKind = ActionKindFor(card.Title) ?? card.MediaKind;
            cards.Add(card);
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
            SetVideoId = ReadString(item, "playlistItemData", "playlistSetVideoId"),
            IsSavedSong = ReadSaving(item)?.IsSaved,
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
        SetVideoId = card.SetVideoId,
        IsSavedSong = card.IsSavedSong,
    };

    private static string ShelfTitleFor(HomeCard card) => card.MediaKind switch
    {
        CardKind.Song => PageTab.Songs,
        CardKind.Video => PageTab.Videos,
        CardKind.Album => PageTab.Albums,
        "artist" => PageTab.Artists,
        CardKind.Playlist => PageTab.Playlists,
        _ => "results",
    };

    private static string? MediaKindForTab(string tab) => tab.ToLowerInvariant() switch
    {
        PageTab.Songs => CardKind.Song,
        PageTab.Videos => CardKind.Video,
        PageTab.Albums => CardKind.Album,
        PageTab.Artists => "artist",
        _ => null,
    };

    // These library cards have no page. Every request asks for English, so their names are always the same.
    private static string? ActionKindFor(string title) => title switch
    {
        "Shuffle all" => CardKind.Shuffle,
        "New playlist" => CardKind.NewPlaylist,
        _ => null,
    };

    private static string MediaKindFor(string videoId, string browseId, string subtitle)
    {
        if (!string.IsNullOrWhiteSpace(browseId))
        {
            if (browseId.StartsWith("MPRE", StringComparison.OrdinalIgnoreCase)) return CardKind.Album;
            if (browseId.StartsWith("UC", StringComparison.OrdinalIgnoreCase) || browseId.StartsWith("MPLA", StringComparison.OrdinalIgnoreCase)) return "artist";
            if (browseId.StartsWith("VL", StringComparison.OrdinalIgnoreCase) || browseId.StartsWith("RD", StringComparison.OrdinalIgnoreCase)) return CardKind.Playlist;
        }
        if (subtitle.StartsWith("Song", StringComparison.OrdinalIgnoreCase)) return CardKind.Song;
        if (subtitle.StartsWith("Video", StringComparison.OrdinalIgnoreCase)) return CardKind.Video;
        if (subtitle.StartsWith("Album", StringComparison.OrdinalIgnoreCase) || subtitle.StartsWith("Single", StringComparison.OrdinalIgnoreCase) || subtitle.StartsWith("EP", StringComparison.OrdinalIgnoreCase)) return CardKind.Album;
        if (subtitle.StartsWith("Artist", StringComparison.OrdinalIgnoreCase)) return "artist";
        if (subtitle.StartsWith("Playlist", StringComparison.OrdinalIgnoreCase)) return CardKind.Playlist;
        return string.IsNullOrWhiteSpace(videoId) ? "" : CardKind.Song;
    }

    private static string HrefFor(string videoId, string browseId, string playlistId)
    {
        if (!string.IsNullOrWhiteSpace(videoId))
        {
            var href = MusicUrl.Watch + videoId;
            if (!string.IsNullOrWhiteSpace(playlistId)) href += "&list=" + playlistId;
            return href;
        }
        if (string.IsNullOrWhiteSpace(browseId)) return "";
        if (browseId.StartsWith("VL", StringComparison.OrdinalIgnoreCase))
            return MusicUrl.Playlist + browseId[2..];
        return MusicUrl.Browse + browseId;
    }

    private static string ChannelHref(JsonElement item)
    {
        foreach (var node in Walk(item))
        {
            if (node.ValueKind != JsonValueKind.Object) continue;
            var browseId = ReadString(node, "navigationEndpoint", "browseEndpoint", "browseId");
            if (browseId.StartsWith("UC", StringComparison.OrdinalIgnoreCase))
                return MusicUrl.Browse + browseId;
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
