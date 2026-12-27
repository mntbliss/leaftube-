using leaftube.Models;

namespace leaftube.Core.Catalog;

internal static class CatalogDedupe
{
    public static CatalogPage Apply(CatalogPage page)
    {
        page.Shelves = page.Shelves.Select(DedupeShelf).Where(shelf => shelf.Cards.Count > 0).ToList();
        page.Tracks = DedupeTracks(page.Tracks);
        return page;
    }

    public static HomeShelf DedupeShelf(HomeShelf shelf)
    {
        shelf.Cards = DedupeCards(shelf.Cards);
        return shelf;
    }

    public static List<HomeCard> DedupeCards(IEnumerable<HomeCard> cards)
    {
        var musicIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var musicTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prepared = new List<HomeCard>();
        foreach (var card in cards)
        {
            if (!CatalogTitleHelper.HasRealTitle(card.Title) && YoutubeUrlHelper.IsWatchUrl(card.Href))
                continue;
            prepared.Add(card);
            if (YoutubeUrlHelper.IsYoutubeMusicUrl(card.Href) && YoutubeUrlHelper.IsWatchUrl(card.Href))
            {
                var id = YoutubeUrlHelper.ReadVideoId(card.Href);
                if (!string.IsNullOrWhiteSpace(id)) musicIds.Add(id);
                var key = NormalizeTitle(card.Title);
                if (!string.IsNullOrWhiteSpace(key)) musicTitles.Add(key);
            }
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<HomeCard>();
        foreach (var card in PreferMusic(prepared))
        {
            var id = YoutubeUrlHelper.ReadVideoId(card.Href);
            var titleKey = NormalizeTitle(card.Title);
            var isYoutube = YoutubeUrlHelper.IsRegularYoutubeUrl(card.Href);
            if (isYoutube && ((!string.IsNullOrWhiteSpace(id) && musicIds.Contains(id)) || (!string.IsNullOrWhiteSpace(titleKey) && musicTitles.Contains(titleKey))))
                continue;
            if (!string.IsNullOrWhiteSpace(id) && !seenIds.Add(id))
                continue;
            if (YoutubeUrlHelper.IsWatchUrl(card.Href) && !string.IsNullOrWhiteSpace(titleKey) && !seenTitles.Add(titleKey + "|" + (card.MediaKind ?? "")))
            {
                if (string.Equals(card.MediaKind, "song", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(card.MediaKind, "video", StringComparison.OrdinalIgnoreCase)
                    || string.IsNullOrWhiteSpace(card.MediaKind))
                    continue;
            }
            result.Add(card);
        }
        return result;
    }

    public static List<CatalogTrack> DedupeTracks(IEnumerable<CatalogTrack> tracks)
    {
        var cards = tracks.Select(track => new HomeCard
        {
            Title = track.Title,
            Subtitle = track.Subtitle,
            ThumbnailUrl = track.ThumbnailUrl,
            Href = track.Href,
            ChannelHref = track.ChannelHref,
            MediaKind = HomeShelfRenderer.ResolveMediaKind(new HomeCard { Href = track.Href }),
        });
        return DedupeCards(cards).Select(card => new CatalogTrack
        {
            Title = card.Title,
            Subtitle = card.Subtitle,
            ThumbnailUrl = card.ThumbnailUrl,
            Href = card.Href,
            ChannelHref = card.ChannelHref,
            Duration = tracks.FirstOrDefault(track => string.Equals(track.Href, card.Href, StringComparison.OrdinalIgnoreCase))?.Duration ?? "",
        }).ToList();
    }

    private static IEnumerable<HomeCard> PreferMusic(IEnumerable<HomeCard> cards) =>
        cards.OrderBy(card => YoutubeUrlHelper.IsRegularYoutubeUrl(card.Href) ? 1 : 0)
            .ThenBy(card => string.Equals(card.MediaKind, "video", StringComparison.OrdinalIgnoreCase) ? 1 : 0);

    private static string NormalizeTitle(string? title) =>
        string.Join(" ", (title ?? "").Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
