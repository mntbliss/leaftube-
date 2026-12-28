using System.Text.RegularExpressions;

namespace leaftube.UI.Helpers;

internal static class ImageFallbackHelper
{
    // How tall the images of LowResUrl are, at least.
    public const int LowResHeight = 180;

    public static IEnumerable<string> BuildFallbacks(string? thumbnailUrl, string? href = null)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in Enumerate(thumbnailUrl, href))
        {
            if (string.IsNullOrWhiteSpace(candidate) || !seen.Add(candidate)) continue;
            yield return candidate;
        }
    }

    public static string? LowResUrl(string? thumbnailUrl, string? href = null)
    {
        var url = thumbnailUrl ?? "";
        if (TryVideoId(url, href, out var videoId))
            return $"https://i.ytimg.com/vi/{videoId}/mqdefault.jpg";
        if (IsGoogleImage(url) && url.Contains('='))
            return url.Split('=')[0] + "=w226-h226-l90-rj";
        return string.IsNullOrWhiteSpace(url) ? BuildFallbacks(url, href).FirstOrDefault() : url;
    }

    public static IEnumerable<string> HighResUrls(string? thumbnailUrl, string? href = null)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var url = thumbnailUrl ?? "";
        if (TryVideoId(url, href, out var videoId))
        {
            foreach (var size in new[] { "maxresdefault", "sddefault", "hqdefault" })
            {
                var candidate = $"https://i.ytimg.com/vi/{videoId}/{size}.jpg";
                if (seen.Add(candidate)) yield return candidate;
            }
        }

        if (IsGoogleImage(url))
        {
            var stem = url.Contains('=') ? url.Split('=')[0] : url;
            foreach (var candidate in new[] { stem + "=w544-h544-l90-rj", stem + "=s544", stem + "=s0", stem })
            {
                if (seen.Add(candidate)) yield return candidate;
            }
        }

        foreach (var candidate in BuildFallbacks(thumbnailUrl, href))
        {
            if (seen.Add(candidate)) yield return candidate;
        }
    }

    private static IEnumerable<string> Enumerate(string? thumbnailUrl, string? href)
    {
        var url = thumbnailUrl ?? "";
        if (!string.IsNullOrWhiteSpace(url))
            yield return url;

        if (url.Contains("i.ytimg.com", StringComparison.OrdinalIgnoreCase) || url.Contains("img.youtube.com", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var size in new[] { "hqdefault", "mqdefault", "sddefault", "maxresdefault", "0" })
                yield return Regex.Replace(url, @"/(default|mqdefault|hqdefault|sddefault|maxresdefault|0)\.jpg", "/" + size + ".jpg", RegexOptions.IgnoreCase);
        }

        if (IsGoogleImage(url) && url.Contains('='))
        {
            var stem = url.Split('=')[0];
            yield return stem + "=w544-h544-l90-rj";
            yield return stem + "=w226-h226-l90-rj";
            yield return stem + "=s544";
            yield return stem;
        }

        if (TryVideoId(url, href, out var videoId))
        {
            foreach (var size in new[] { "hqdefault", "mqdefault", "sddefault", "maxresdefault", "0" })
                yield return $"https://i.ytimg.com/vi/{videoId}/{size}.jpg";
        }
    }

    private static bool TryVideoId(string url, string? href, out string videoId)
    {
        var videoIdMatch = Regex.Match(href ?? "", @"[?&]v=([^&]+)");
        if (!videoIdMatch.Success)
            videoIdMatch = Regex.Match(url, @"/(?:vi|vi_webp)/([^/]+)/", RegexOptions.IgnoreCase);
        videoId = videoIdMatch.Success ? videoIdMatch.Groups[1].Value : "";
        return videoIdMatch.Success;
    }

    private static bool IsGoogleImage(string url) =>
        url.Contains("googleusercontent.com", StringComparison.OrdinalIgnoreCase)
        || url.Contains("ggpht.com", StringComparison.OrdinalIgnoreCase);
}
