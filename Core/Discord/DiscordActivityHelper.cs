using System.Text.RegularExpressions;
using leaftube.Models;

namespace leaftube.Core.Discord;

public static class DiscordActivityHelper
{
    public static DiscordActivity? BuildDiscordActivity(NowPlaying? nowPlaying, DiscordRichPresenceSettings options)
    {
        if (nowPlaying is null) return null;

        var watchUrl = nowPlaying.WatchUrl ?? "";
        var videoIdMatch = Regex.Match(watchUrl, @"[?&]v=([^&]+)");
        var videoId = videoIdMatch.Success ? videoIdMatch.Groups[1].Value : null;
        if (string.IsNullOrEmpty(videoId) && string.IsNullOrWhiteSpace(nowPlaying.ThumbnailUrl)) return null;

        var largeImageKey = options.LargeImageKeyListening;
        if (!string.IsNullOrEmpty(videoId))
            largeImageKey = $"https://img.youtube.com/vi/{videoId}/maxresdefault.jpg";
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
            State = nowPlaying.IsPaused ? stateText + " · paused" : stateText,
            LargeImageKey = largeImageKey,
            LargeImageText = string.IsNullOrWhiteSpace(nowPlaying.Channel) ? options.IdleLargeImageText : nowPlaying.Channel,
            StartTimestamp = nowPlaying.IsPaused ? 0 : startTimestamp,
            EndTimestamp = !nowPlaying.IsPaused && durationSeconds > 0 ? startTimestamp + (long)Math.Ceiling(durationSeconds) : 0,
            IsPaused = nowPlaying.IsPaused,
        };

        var buttons = new List<DiscordActivityButton>();
        var leafWatchUrl = DeepLinkHelper.BuildLeafDeepLinkFromWatchUrl(watchUrl, safePosition);
        if (!string.IsNullOrEmpty(leafWatchUrl))
        {
            buttons.Add(new DiscordActivityButton
            {
                Label = nowPlaying.IsVideo ? options.WatchButtonText : options.ListenButtonText,
                Url = leafWatchUrl,
            });
        }
        if (!string.IsNullOrWhiteSpace(options.CustomButtonText) && !string.IsNullOrWhiteSpace(options.CustomButtonUrl))
        {
            buttons.Add(new DiscordActivityButton
            {
                Label = options.CustomButtonText,
                Url = options.CustomButtonUrl,
            });
        }
        if (buttons.Count > 0) activity.Buttons = buttons;
        return activity;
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
