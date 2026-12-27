using System.Text.RegularExpressions;

namespace leaftube.Core.Links;

internal static class MediaIdHelper
{
    public static string ReadDisplayId(string? pageUrl, string? videoId)
    {
        var pageId = ReadIdFromUrl(pageUrl);
        if (!string.IsNullOrWhiteSpace(pageId))
            return pageId;
        return string.IsNullOrWhiteSpace(videoId) ? "" : videoId.Trim();
    }

    public static string ReadIdFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try
        {
            var uri = url.Contains("://", StringComparison.Ordinal) ? new Uri(url) : new Uri(new Uri("https://music.youtube.com"), url);
            var videoId = ReadQuery(uri.Query, "v");
            if (!string.IsNullOrWhiteSpace(videoId)) return videoId;
            var listId = ReadQuery(uri.Query, "list");
            if (!string.IsNullOrWhiteSpace(listId)) return listId;
            var path = uri.AbsolutePath.Trim('/');
            if (path.StartsWith("playlist/", StringComparison.OrdinalIgnoreCase))
                return path["playlist/".Length..];
        }
        catch
        {
        }
        return "";
    }

    public static (string RawUrl, string LeafUrl) BuildUrls(string? typedId)
    {
        var id = (typedId ?? "").Trim();
        if (string.IsNullOrWhiteSpace(id)) return ("", "");

        if (id.StartsWith("leaf://", StringComparison.OrdinalIgnoreCase))
        {
            var parsed = DeepLinkHelper.ParseLeafProtocolUrl(id);
            if (parsed is null) return ("", "");
            return (parsed.TargetUrl, id);
        }

        if (id.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || id.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var leaf = DeepLinkHelper.BuildLeafDeepLinkFromWatchUrl(id, 0);
            if (string.IsNullOrWhiteSpace(leaf))
            {
                var extracted = ReadIdFromUrl(id);
                leaf = string.IsNullOrWhiteSpace(extracted) ? "" : "leaf:///" + extracted;
            }
            return (id, leaf);
        }

        if (id.StartsWith("watch?v=", StringComparison.OrdinalIgnoreCase))
            id = id["watch?v=".Length..];
        else if (id.StartsWith("playlist?list=", StringComparison.OrdinalIgnoreCase))
            id = id["playlist?list=".Length..];
        else if (id.StartsWith("playlist?=", StringComparison.OrdinalIgnoreCase))
            id = id["playlist?=".Length..];
        else if (id.StartsWith("playlist/", StringComparison.OrdinalIgnoreCase))
            id = id["playlist/".Length..];

        id = id.Split('&', 2)[0].Trim();
        if (!Regex.IsMatch(id, "^[a-zA-Z0-9_-]{4,}$")) return ("", "");

        if (IsPlaylistId(id))
            return ($"https://music.youtube.com/playlist?list={id}", $"leaf:///playlist/{id}");

        return ($"https://music.youtube.com/watch?v={id}", $"leaf:///{id}");
    }

    public static bool IsPlaylistId(string id)
    {
        return id.StartsWith("PL", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("OL", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("RD", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("UU", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("LL", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("VL", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadQuery(string query, string key)
    {
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 0) continue;
            if (!string.Equals(Uri.UnescapeDataString(pair[0]), key, StringComparison.OrdinalIgnoreCase)) continue;
            return pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : "";
        }
        return "";
    }
}
