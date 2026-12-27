namespace leaftube.Core.Catalog;

internal static class YoutubeUrlHelper
{
    public static bool IsYoutubeMusicUrl(string? url)
    {
        return !string.IsNullOrWhiteSpace(url) && url.Contains("music.youtube.com", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAlbumUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        return url.Contains("/browse/MPRE", StringComparison.OrdinalIgnoreCase)
            || url.Contains("list=OLAK", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAlbumBrowseUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) && url.Contains("/browse/MPRE", StringComparison.OrdinalIgnoreCase);

    public static bool IsAlbumPlaylistUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) && url.Contains("list=OLAK", StringComparison.OrdinalIgnoreCase);

    public static string ReadAlbumBrowseId(string? url)
    {
        if (!IsAlbumBrowseUrl(url)) return "";
        try
        {
            var uri = url!.Contains("://", StringComparison.Ordinal) ? new Uri(url) : new Uri(new Uri("https://music.youtube.com"), url);
            var path = uri.AbsolutePath;
            var index = path.IndexOf("/browse/", StringComparison.OrdinalIgnoreCase);
            if (index < 0) return "";
            return path[(index + "/browse/".Length)..].Trim('/');
        }
        catch
        {
            return "";
        }
    }

    public static bool UrlContainsAlbumBrowseId(string? currentUrl, string? requestedUrl)
    {
        var browseId = ReadAlbumBrowseId(requestedUrl);
        return !string.IsNullOrWhiteSpace(browseId)
            && !string.IsNullOrWhiteSpace(currentUrl)
            && currentUrl.Contains(browseId, StringComparison.OrdinalIgnoreCase);
    }

    public static bool AlbumRedirectMatches(string? currentUrl, string? requestedUrl, string? urlBeforeNavigate, bool sawRequestedAlbumBrowse, string? previousPlaylistId)
    {
        if (!IsAlbumBrowseUrl(requestedUrl) || !IsAlbumPlaylistUrl(currentUrl)) return false;
        var currentPlaylistId = ReadPlaylistId(currentUrl);
        if (string.IsNullOrWhiteSpace(currentPlaylistId)) return false;
        if (!string.IsNullOrWhiteSpace(previousPlaylistId)
            && string.Equals(currentPlaylistId, previousPlaylistId, StringComparison.OrdinalIgnoreCase))
            return false;
        if (sawRequestedAlbumBrowse) return true;
        if (string.IsNullOrWhiteSpace(urlBeforeNavigate)) return false;
        return !IsSame(currentUrl, urlBeforeNavigate);
    }

    public static bool IsRegularYoutubeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || IsYoutubeMusicUrl(url)) return false;
        return url.Contains("youtube.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtu.be", StringComparison.OrdinalIgnoreCase);
    }

    public static string CanonicalizeHref(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try
        {
            var uri = url.Contains("://", StringComparison.Ordinal)
                ? new Uri(url)
                : new Uri(new Uri("https://music.youtube.com"), url);
            var path = uri.AbsolutePath;
            while (path.Contains("/browse/browse/", StringComparison.OrdinalIgnoreCase))
                path = path.Replace("/browse/browse/", "/browse/", StringComparison.OrdinalIgnoreCase);
            if (path.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase))
                path = "/browse/" + path["/channel/".Length..];
            var builder = new UriBuilder(uri) { Path = path };
            if (IsRegularYoutubeUrl(uri.AbsoluteUri) && path.StartsWith("/watch", StringComparison.OrdinalIgnoreCase))
            {
                var videoId = GetQueryValue(uri.Query, "v");
                return string.IsNullOrWhiteSpace(videoId)
                    ? builder.Uri.AbsoluteUri
                    : "https://www.youtube.com/watch?v=" + videoId;
            }
            return builder.Uri.AbsoluteUri;
        }
        catch
        {
            return url.Trim();
        }
    }

    public static string ChannelHrefFromId(string? channelId)
    {
        if (string.IsNullOrWhiteSpace(channelId)) return "";
        var id = channelId.Trim();
        if (id.StartsWith("browse/", StringComparison.OrdinalIgnoreCase))
            id = id["browse/".Length..];
        return id.StartsWith("UC", StringComparison.OrdinalIgnoreCase)
            ? "https://music.youtube.com/browse/" + id
            : "";
    }

    public static bool IsAllowedBrowseUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        return url.Contains("youtube.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtu.be", StringComparison.OrdinalIgnoreCase)
            || url.Contains("google.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("googleapis.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("gstatic.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("ggpht.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("ytimg.com", StringComparison.OrdinalIgnoreCase);
    }

    public static string ReadChannelId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try
        {
            var uri = url.Contains("://", StringComparison.Ordinal) ? new Uri(url) : new Uri(new Uri("https://music.youtube.com"), url);
            var path = uri.AbsolutePath.Trim('/');
            while (path.StartsWith("browse/browse/", StringComparison.OrdinalIgnoreCase))
                path = path["browse/".Length..];
            if (path.StartsWith("browse/", StringComparison.OrdinalIgnoreCase))
                path = path["browse/".Length..];
            else if (path.StartsWith("channel/", StringComparison.OrdinalIgnoreCase))
                path = path["channel/".Length..];
            var id = path.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            return id.StartsWith("UC", StringComparison.OrdinalIgnoreCase) ? id : "";
        }
        catch
        {
            return "";
        }
    }

    public static bool IsAllowedSessionUrl(string? url, bool allowLogin)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (IsYoutubeMusicUrl(url)) return true;
        if (!allowLogin) return false;
        return url.Contains("accounts.google.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("accounts.youtube.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtube.com/signin", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtube.com/accounts", StringComparison.OrdinalIgnoreCase)
            || url.Contains("google.com/accounts", StringComparison.OrdinalIgnoreCase)
            || url.Contains("googleapis.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("gstatic.com", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsWatchUrl(string? url)
    {
        return !string.IsNullOrWhiteSpace(url) && url.Contains("watch?", StringComparison.OrdinalIgnoreCase);
    }

    public static string ReadVideoId(string? href)
    {
        if (string.IsNullOrWhiteSpace(href)) return "";
        try
        {
            var uri = href.Contains("://", StringComparison.Ordinal) ? new Uri(href) : new Uri(new Uri("https://music.youtube.com"), href);
            return GetQueryValue(uri.Query, "v");
        }
        catch
        {
            return "";
        }
    }

    public static string ReadPlaylistId(string? href)
    {
        if (string.IsNullOrWhiteSpace(href)) return "";
        try
        {
            var uri = href.Contains("://", StringComparison.Ordinal) ? new Uri(href) : new Uri(new Uri("https://music.youtube.com"), href);
            var list = GetQueryValue(uri.Query, "list");
            if (!string.IsNullOrWhiteSpace(list)) return list;
            var path = uri.AbsolutePath;
            var browseIndex = path.IndexOf("/browse/VL", StringComparison.OrdinalIgnoreCase);
            if (browseIndex >= 0)
                return path[(browseIndex + "/browse/VL".Length)..].Trim('/');
            return "";
        }
        catch
        {
            return "";
        }
    }

    public static string WithPlaylistId(string href, string? playlistId)
    {
        if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(playlistId)) return href;
        if (!string.IsNullOrWhiteSpace(ReadPlaylistId(href))) return href;
        return href + (href.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "list=" + Uri.EscapeDataString(playlistId);
    }

    public static string Normalize(string url)
    {
        try
        {
            var uri = new Uri(url);
            return uri.Host.ToLowerInvariant() + uri.AbsolutePath.TrimEnd('/').ToLowerInvariant() + uri.Query;
        }
        catch
        {
            return url.Trim().ToLowerInvariant();
        }
    }

    public static bool IsSame(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        try
        {
            var leftUri = new Uri(left);
            var rightUri = new Uri(right);
            return string.Equals(leftUri.Host, rightUri.Host, StringComparison.OrdinalIgnoreCase)
                && string.Equals(leftUri.AbsolutePath.TrimEnd('/'), rightUri.AbsolutePath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
                && string.Equals(leftUri.Query, rightUri.Query, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool UrlMatchesRequest(string? actualUrl, string requestedUrl)
    {
        if (string.IsNullOrWhiteSpace(actualUrl) || string.IsNullOrWhiteSpace(requestedUrl)) return false;
        try
        {
            var actual = new Uri(actualUrl);
            var requested = new Uri(requestedUrl, UriKind.RelativeOrAbsolute);
            if (!requested.IsAbsoluteUri)
                requested = new Uri(new Uri("https://music.youtube.com"), requestedUrl);

            var actualPath = NormalizePath(actual.AbsolutePath);
            var requestedPath = NormalizePath(requested.AbsolutePath);

            if (requestedPath.StartsWith("/watch", StringComparison.OrdinalIgnoreCase))
            {
                var wantedVideo = GetQueryValue(requested.Query, "v");
                var actualVideo = GetQueryValue(actual.Query, "v");
                if (!string.IsNullOrWhiteSpace(wantedVideo) && string.Equals(wantedVideo, actualVideo, StringComparison.OrdinalIgnoreCase))
                    return true;
                return actualPath.StartsWith("/watch", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(wantedVideo)
                    && actual.AbsoluteUri.Contains(wantedVideo, StringComparison.OrdinalIgnoreCase);
            }

            if (requestedPath.StartsWith("/search", StringComparison.OrdinalIgnoreCase))
            {
                return actualPath.StartsWith("/search", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(GetQueryValue(actual.Query, "q"), GetQueryValue(requested.Query, "q"), StringComparison.OrdinalIgnoreCase);
            }

            if (requestedPath.StartsWith("/playlist", StringComparison.OrdinalIgnoreCase) || requestedPath.Contains("/browse/VL", StringComparison.OrdinalIgnoreCase))
            {
                var listId = GetQueryValue(requested.Query, "list");
                if (string.IsNullOrWhiteSpace(listId) && requestedPath.Contains("/browse/VL", StringComparison.OrdinalIgnoreCase))
                    listId = requestedPath[(requestedPath.IndexOf("/browse/VL", StringComparison.OrdinalIgnoreCase) + "/browse/VL".Length)..];
                return !string.IsNullOrWhiteSpace(listId)
                    && (actual.Query.Contains("list=" + listId, StringComparison.OrdinalIgnoreCase)
                        || actualPath.Contains(listId, StringComparison.OrdinalIgnoreCase)
                        || actual.AbsoluteUri.Contains("VL" + listId, StringComparison.OrdinalIgnoreCase));
            }

            if (requestedPath.Contains("/browse/mpre", StringComparison.OrdinalIgnoreCase))
            {
                var browseId = requestedPath["/browse/".Length..];
                return actualPath.Contains(browseId, StringComparison.OrdinalIgnoreCase)
                    || actual.AbsoluteUri.Contains(browseId, StringComparison.OrdinalIgnoreCase);
            }

            if (requestedPath.StartsWith("/browse/", StringComparison.OrdinalIgnoreCase)
                || requestedPath.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase)
                || requestedPath.StartsWith("/profile", StringComparison.OrdinalIgnoreCase))
            {
                var browseId = requestedPath.StartsWith("/browse/", StringComparison.OrdinalIgnoreCase)
                    ? requestedPath["/browse/".Length..]
                    : requestedPath.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase)
                        ? requestedPath["/channel/".Length..]
                        : requestedPath["/profile".Length..].Trim('/');
                if (string.IsNullOrWhiteSpace(browseId))
                    return actualPath.StartsWith("/profile", StringComparison.OrdinalIgnoreCase)
                        || actualPath.StartsWith("/channel", StringComparison.OrdinalIgnoreCase);
                return actualPath.Contains(browseId, StringComparison.OrdinalIgnoreCase)
                    || actual.AbsoluteUri.Contains(browseId, StringComparison.OrdinalIgnoreCase);
            }

            if (requestedPath.StartsWith("/library", StringComparison.OrdinalIgnoreCase))
            {
                if (actualPath is "/" or "") return false;
                if (actualPath.Equals(requestedPath, StringComparison.OrdinalIgnoreCase)) return true;
                if (requestedPath == "/library" && actualPath.StartsWith("/library", StringComparison.OrdinalIgnoreCase)) return true;
                if (requestedPath.EndsWith("/playlists", StringComparison.OrdinalIgnoreCase) && (actual.AbsoluteUri.Contains("liked_playlists", StringComparison.OrdinalIgnoreCase) || actualPath.Contains("/library/playlists", StringComparison.OrdinalIgnoreCase))) return true;
                if (requestedPath.EndsWith("/songs", StringComparison.OrdinalIgnoreCase) && (actual.AbsoluteUri.Contains("liked_videos", StringComparison.OrdinalIgnoreCase) || actualPath.Contains("/library/songs", StringComparison.OrdinalIgnoreCase))) return true;
                if (requestedPath.EndsWith("/albums", StringComparison.OrdinalIgnoreCase) && (actual.AbsoluteUri.Contains("liked_albums", StringComparison.OrdinalIgnoreCase) || actualPath.Contains("/library/albums", StringComparison.OrdinalIgnoreCase))) return true;
                if (requestedPath.EndsWith("/artists", StringComparison.OrdinalIgnoreCase) && (actual.AbsoluteUri.Contains("corpus_artists", StringComparison.OrdinalIgnoreCase) || actualPath.Contains("/library/artists", StringComparison.OrdinalIgnoreCase))) return true;
                return false;
            }

            return string.Equals(actualPath, requestedPath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return IsSame(actualUrl, requestedUrl);
        }
    }

    public static bool PageMatchesRequest(string? pageKind, string? pageHref, string requestedUrl)
    {
        var requestedSection = SectionForUrl(requestedUrl);
        var expectedKind = requestedSection == "player" ? "player" : requestedSection;
        if (!string.IsNullOrWhiteSpace(pageKind)
            && !string.Equals(pageKind, expectedKind, StringComparison.OrdinalIgnoreCase)
            && !(expectedKind == "profile" && pageKind is "detail" or "profile")
            && !(expectedKind == "detail" && pageKind is "detail" or "profile" or "album" or "playlist"))
            return false;
        if (!string.IsNullOrWhiteSpace(pageHref))
            return UrlMatchesRequest(pageHref, requestedUrl);
        return string.Equals(pageKind, expectedKind, StringComparison.OrdinalIgnoreCase);
    }

    public static string SectionForUrl(string url)
    {
        try
        {
            var canonical = CanonicalizeHref(url);
            var path = new Uri(canonical).AbsolutePath.TrimEnd('/').ToLowerInvariant();
            while (path.Contains("/browse/browse/"))
                path = path.Replace("/browse/browse/", "/browse/");
            if (path is "" or "/") return "home";
            if (path.StartsWith("/explore")) return "explore";
            if (path.StartsWith("/library")) return "library";
            if (path.StartsWith("/search")) return "search";
            if (path.StartsWith("/watch")) return "player";
            if (path.StartsWith("/channel") || path.StartsWith("/profile") || path.StartsWith("/browse/uc")) return "profile";
            return "detail";
        }
        catch
        {
            return "detail";
        }
    }

    private static string NormalizePath(string path)
    {
        var trimmed = (path ?? "").TrimEnd('/');
        return string.IsNullOrWhiteSpace(trimmed) ? "/" : trimmed.ToLowerInvariant();
    }

    private static string GetQueryValue(string query, string key)
    {
        if (string.IsNullOrWhiteSpace(query)) return "";
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 0) continue;
            if (!string.Equals(Uri.UnescapeDataString(pair[0]), key, StringComparison.OrdinalIgnoreCase)) continue;
            return pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : "";
        }
        return "";
    }
}
