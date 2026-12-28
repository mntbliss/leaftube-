namespace leaftube.Core.Playback;

public sealed record VideoQualityChoice(string Id, string Name);

// What the player offers for the current video, which level it was told to use, and what it plays now.
public sealed class VideoQualityState
{
    public List<string> Levels { get; set; } = [];
    public string Chosen { get; set; } = VideoQuality.Auto;
    public string Playing { get; set; } = "";
}

public static class VideoQuality
{
    public const string Auto = "auto";
    public const string Default = "hd1080";

    // Best first. The ids are YouTube's own names, also used in quality.js.
    public static readonly VideoQualityChoice[] Choices =
    [
        new("highres", "4320p"),
        new("hd2880", "2880p"),
        new("hd2160", "2160p"),
        new("hd1440", "1440p"),
        new("hd1080", "1080p"),
        new("hd720", "720p"),
        new("large", "480p"),
        new("medium", "360p"),
        new("small", "240p"),
        new("tiny", "144p"),
        new(Auto, Auto),
    ];

    public static string NameOf(string id) => Array.Find(Choices, choice => choice.Id == id)?.Name ?? id;
}
