using System.Text.RegularExpressions;

namespace leaftube.Core.Discord;

public static class DiscordActivityHelper
{
    // Longer texts make Discord refuse the whole update.
    private const int MaxTextLength = 128;
    private const int MaxButtonLabelLength = 32;
    private const int MaxButtonUrlLength = 512;
    private const string PausedSuffix = " · paused";

    public static DiscordActivity? BuildDiscordActivity(NowPlaying? nowPlaying, DiscordRichPresenceSettings options)
    {
        if (nowPlaying is null) return null;

        var watchUrl = nowPlaying.WatchUrl ?? "";
        var videoIdMatch = Regex.Match(watchUrl, @"[?&]v=([^&]+)");
        var videoId = videoIdMatch.Success ? videoIdMatch.Groups[1].Value : null;
        if (string.IsNullOrEmpty(videoId) && string.IsNullOrWhiteSpace(nowPlaying.ThumbnailUrl)) return null;

        var largeImageKey = options.LargeImageKeyListening;
        if (!string.IsNullOrEmpty(videoId))
            // Every video has this size. The biggest one is missing for some, and Discord would show a question mark.
            largeImageKey = $"https://i.ytimg.com/vi/{videoId}/mqdefault.jpg";
        else if (!string.IsNullOrWhiteSpace(nowPlaying.ThumbnailUrl))
            largeImageKey = UpgradeThumbnailUrl(nowPlaying.ThumbnailUrl);

        var rawTitle = (nowPlaying.Title ?? "").Trim();
        var stateText = rawTitle.Length >= 2 ? rawTitle : (options.IdleStateText ?? "").Trim();
        if (stateText.Length < 2) stateText = "♪ ♪";

        var nowSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var safePosition = double.IsFinite(nowPlaying.PositionSeconds) ? nowPlaying.PositionSeconds : 0;

        var durationSeconds = double.IsFinite(nowPlaying.DurationSeconds) ? nowPlaying.DurationSeconds : 0;
        var startTimestamp = Math.Max(0, nowSeconds - (long)Math.Floor(safePosition));
        var activity = new DiscordActivity
        {
            Details = "₊˚✧ ◡◠◡◜🌺◝◡◠◡ ✧˚₊",
            State = nowPlaying.IsPaused ? Shorten(stateText, MaxTextLength - PausedSuffix.Length) + PausedSuffix : Shorten(stateText, MaxTextLength),
            LargeImageKey = largeImageKey,
            LargeImageText = LargeTextFor(nowPlaying, options),
            StartTimestamp = nowPlaying.IsPaused ? 0 : startTimestamp,
            EndTimestamp = !nowPlaying.IsPaused && durationSeconds > 0 ? startTimestamp + (long)Math.Ceiling(durationSeconds) : 0,
            IsPaused = nowPlaying.IsPaused,
        };

        var buttons = new List<DiscordActivityButton>();
        var leafWatchUrl = DeepLinkHelper.BuildLeafDeepLinkFromWatchUrl(watchUrl, safePosition, nowPlaying.IsPaused ? null : startTimestamp);
        if (!string.IsNullOrEmpty(leafWatchUrl))
        {
            AddButton(buttons, nowPlaying.IsVideo ? options.WatchButtonText : options.ListenButtonText, leafWatchUrl);
        }
        AddButton(buttons, options.CustomButtonText, options.CustomButtonUrl);
        if (buttons.Count > 0) activity.Buttons = buttons;
        return activity;
    }

    private static string? LargeTextFor(NowPlaying nowPlaying, DiscordRichPresenceSettings options)
    {
        var text = string.IsNullOrWhiteSpace(nowPlaying.Channel) ? options.IdleLargeImageText : nowPlaying.Channel;
        text = Shorten(text?.Trim() ?? "", MaxTextLength);
        return text.Length >= 2 ? text : null;
    }

    private static void AddButton(List<DiscordActivityButton> buttons, string? label, string? url)
    {
        if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(url)) return;
        if (url.Length > MaxButtonUrlLength || !Uri.TryCreate(url, UriKind.Absolute, out _)) return;
        buttons.Add(new DiscordActivityButton { Label = Shorten(label.Trim(), MaxButtonLabelLength), Url = url });
    }

    private static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength) return text;
        var end = maxLength - 1;
        // Do not cut an emoji in half.
        if (char.IsHighSurrogate(text[end - 1])) end--;
        return text[..end] + "…";
    }

    public static string UpgradeThumbnailUrl(string thumbnailUrl)
    {
        if (string.IsNullOrWhiteSpace(thumbnailUrl)) return thumbnailUrl;
        var upgraded = thumbnailUrl
            .Replace("=w60-h60-", "=w512-h512-")
            .Replace("=w120-h120-", "=w512-h512-")
            .Replace("=w226-h226-", "=w512-h512-");
        if (upgraded.Contains("i.ytimg.com", StringComparison.OrdinalIgnoreCase))
        {
            upgraded = Regex.Replace(upgraded, @"/(default|mqdefault|sddefault|maxresdefault)\.jpg", "/hqdefault.jpg");
        }
        return upgraded;
    }
}
