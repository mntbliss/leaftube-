namespace leaftube.Core.Catalog;

internal static class ThumbnailHelper
{
    public static string KeepOriginal(string? thumbnailUrl)
    {
        if (string.IsNullOrWhiteSpace(thumbnailUrl)) return "";
        var url = thumbnailUrl.Trim();
        if (url.StartsWith("//", StringComparison.Ordinal)) url = "https:" + url;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[7..];
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("blob:", StringComparison.OrdinalIgnoreCase))
            return "";
        return url;
    }

    public static string Upgrade(string? thumbnailUrl) =>
        DiscordActivityHelper.UpgradeThumbnailUrl(KeepOriginal(thumbnailUrl));

    public static string ForVideoId(string? videoId) =>
        string.IsNullOrWhiteSpace(videoId) ? "" : "https://i.ytimg.com/vi/" + videoId.Trim() + "/hqdefault.jpg";

    public static string Resolve(string? thumbnailUrl, string? videoId)
    {
        var kept = KeepOriginal(thumbnailUrl);
        if (!string.IsNullOrWhiteSpace(kept)) return Upgrade(kept);
        return ForVideoId(videoId);
    }
}
