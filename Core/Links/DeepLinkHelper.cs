using System.Text.RegularExpressions;

namespace leaftube.Core.Links;

public static class DeepLinkHelper
{
    private const string StartedAtName = "at";

    public static LeafProtocolParseResult? ParseLeafProtocolUrl(string? urlText)
    {
        var rawUrl = (urlText ?? "").Trim();
        if (!rawUrl.StartsWith("leaf://", StringComparison.OrdinalIgnoreCase)) return null;

        var body = rawUrl["leaf://".Length..];
        if (string.IsNullOrWhiteSpace(body)) return null;

        var (head, seconds) = ParseSecondsTail(body);
        var targetText = DecodeLeafTarget(head);
        var targetUrl = NormalizeYoutubeTarget(targetText);
        if (targetUrl is null) return null;

        if (seconds == 0) seconds = ReadStartSeconds(targetText);
        return new LeafProtocolParseResult { TargetUrl = targetUrl, Seconds = seconds, StartedAt = ReadStartedAt(targetText) };
    }

    // StartedAt is for a song that is playing: a friend who opens the link later starts at the place where it is by then.
    public static string BuildLeafDeepLinkFromWatchUrl(string watchUrl, double positionSeconds, long? startedAt = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(watchUrl)) return "";
            var parsedWatchUrl = new Uri(watchUrl);
            var hostnameText = parsedWatchUrl.Host.ToLowerInvariant();
            if (hostnameText is not ("music.youtube.com" or "www.music.youtube.com")) return "";

            var pathnameText = parsedWatchUrl.AbsolutePath.ToLowerInvariant();
            var safeSeconds = double.IsFinite(positionSeconds) ? Math.Max(0, (int)Math.Floor(positionSeconds)) : 0;
            var query = ParseQuery(parsedWatchUrl.Query);
            string deepLinkTarget;

            if (pathnameText == "/watch")
            {
                if (ReadWatchParams(query) is not { } safeQueryParams) return "";
                if (startedAt is not null) safeQueryParams.Add(StartedAtName + "=" + startedAt);
                deepLinkTarget = "watch?" + string.Join("&", safeQueryParams);
            }
            else if (pathnameText == "/playlist")
            {
                var playlistIdentifier = query.GetValueOrDefault("list", "").Trim();
                if (!Regex.IsMatch(playlistIdentifier, "^[a-zA-Z0-9_-]{8,}$")) return "";
                deepLinkTarget = "playlist?list=" + Uri.EscapeDataString(playlistIdentifier);
            }
            else if (pathnameText == "/browse")
            {
                var browseIdentifier = query.GetValueOrDefault("browseId", "").Trim();
                if (!Regex.IsMatch(browseIdentifier, "^[a-zA-Z0-9_-]{4,}$")) return "";
                deepLinkTarget = "browse?browseId=" + Uri.EscapeDataString(browseIdentifier);
            }
            else
            {
                return "";
            }

            return $"leaf:///{deepLinkTarget}:{safeSeconds}";
        }
        catch
        {
            return "";
        }
    }

    private static long? ReadStartedAt(string targetText)
    {
        var text = QueryOf(targetText).GetValueOrDefault(StartedAtName, "");
        return Regex.IsMatch(text, @"^\d{9,11}$") ? long.Parse(text) : null;
    }

    // Another way to write the seconds: watch?v=ID&t=90 or &start=90.
    private static int ReadStartSeconds(string targetText)
    {
        var query = QueryOf(targetText);
        return int.TryParse(query.GetValueOrDefault("start", query.GetValueOrDefault("t", "")), out var seconds) ? Math.Max(0, seconds) : 0;
    }

    private static Dictionary<string, string> QueryOf(string targetText) => ParseQuery(targetText.Contains('?') ? targetText.Split('?', 2)[1] : "");

    private static string DecodeLeafTarget(string rawValue)
    {
        try
        {
            return Uri.UnescapeDataString(rawValue.Trim());
        }
        catch
        {
            return rawValue.Trim();
        }
    }

    private static (string Head, int Seconds) ParseSecondsTail(string input)
    {
        var text = input.Trim();
        var match = Regex.Match(text, @"^(.*?)(?::(\d+))?$");
        if (!match.Success) return (text, 0);
        var head = match.Groups[1].Value.Trim();
        var rawSeconds = match.Groups[2].Value;
        if (string.IsNullOrEmpty(rawSeconds)) return (head, 0);
        return int.TryParse(rawSeconds, out var parsed) ? (head, Math.Max(0, parsed)) : (head, 0);
    }

    private static string? NormalizeYoutubeTarget(string targetText)
    {
        var rawTargetText = targetText.Trim();
        if (string.IsNullOrEmpty(rawTargetText)) return null;
        if (Regex.IsMatch(rawTargetText, @"^[a-zA-Z]+://")) return null;

        var trackAlias = Regex.Match(rawTargetText, @"^/?track/([a-zA-Z0-9_-]{8,})$", RegexOptions.IgnoreCase);
        if (trackAlias.Success) return $"https://music.youtube.com/watch?v={trackAlias.Groups[1].Value}";

        var playlistAlias = Regex.Match(rawTargetText, @"^/?playlist/([a-zA-Z0-9_-]{8,})$", RegexOptions.IgnoreCase);
        if (playlistAlias.Success) return $"https://music.youtube.com/playlist?list={playlistAlias.Groups[1].Value}";

        var videoAlias = Regex.Match(rawTargetText, "^/?([a-zA-Z0-9_-]{8,})$");
        if (videoAlias.Success) return $"https://music.youtube.com/watch?v={videoAlias.Groups[1].Value}";

        var normalizedTargetText = rawTargetText.StartsWith('/') ? rawTargetText[1..] : rawTargetText;
        var parts = normalizedTargetText.Split('?', 2);
        var routeName = parts[0].Trim().ToLowerInvariant().TrimEnd('/');
        var query = ParseQuery(parts.Length > 1 ? parts[1] : "");

        if (routeName == "watch")
        {
            if (ReadWatchParams(query) is not { } safeQueryParams) return null;
            return "https://music.youtube.com/watch?" + string.Join("&", safeQueryParams);
        }

        if (routeName == "playlist")
        {
            var playlistIdentifier = query.GetValueOrDefault("list", "").Trim();
            if (!Regex.IsMatch(playlistIdentifier, "^[a-zA-Z0-9_-]{8,}$")) return null;
            return "https://music.youtube.com/playlist?list=" + Uri.EscapeDataString(playlistIdentifier);
        }

        if (routeName == "browse")
        {
            var browseIdentifier = query.GetValueOrDefault("browseId", "").Trim();
            if (!Regex.IsMatch(browseIdentifier, "^[a-zA-Z0-9_-]{4,}$")) return null;
            return "https://music.youtube.com/browse/" + Uri.EscapeDataString(browseIdentifier);
        }

        return null;
    }

    // The parts of a watch address that are safe to keep. Null without a real video id.
    private static List<string>? ReadWatchParams(Dictionary<string, string> query)
    {
        var videoIdentifier = query.GetValueOrDefault("v", "").Trim();
        if (!Regex.IsMatch(videoIdentifier, "^[a-zA-Z0-9_-]{8,}$")) return null;
        var safeQueryParams = new List<string> { "v=" + Uri.EscapeDataString(videoIdentifier) };
        var playlistIdentifier = query.GetValueOrDefault("list", "").Trim();
        if (Regex.IsMatch(playlistIdentifier, "^[a-zA-Z0-9_-]{8,}$"))
            safeQueryParams.Add("list=" + Uri.EscapeDataString(playlistIdentifier));
        // An album is named by its page, because its playlist can have other versions of the songs.
        var albumIdentifier = query.GetValueOrDefault("album", "").Trim();
        if (Regex.IsMatch(albumIdentifier, "^MPRE[a-zA-Z0-9_-]{8,}$"))
            safeQueryParams.Add("album=" + albumIdentifier);
        var playlistIndex = query.GetValueOrDefault("index", "").Trim();
        if (Regex.IsMatch(playlistIndex, @"^\d+$"))
            safeQueryParams.Add("index=" + playlistIndex);
        return safeQueryParams;
    }

    private static Dictionary<string, string> ParseQuery(string queryString)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var trimmed = queryString.TrimStart('?');
        if (string.IsNullOrWhiteSpace(trimmed)) return result;
        foreach (var pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(pieces[0]);
            var value = pieces.Length > 1 ? Uri.UnescapeDataString(pieces[1]) : "";
            result[key] = value;
        }
        return result;
    }
}
