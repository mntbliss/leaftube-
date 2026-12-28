namespace leaftube.Models;

public sealed class AppSettings
{
    public DeveloperSettings Developer { get; set; } = new();
    public WindowSettings Window { get; set; } = new();
    public DiscordRichPresenceSettings DiscordRichPresence { get; set; } = new();
    public YoutubeMusicSettings YoutubeMusic { get; set; } = new();
    public HomeSettings Home { get; set; } = new();
    public PlaybackSettings Playback { get; set; } = new();
    public AnimationSettings Animation { get; set; } = new();
}

public sealed class PlaybackSettings
{
    // How often the shown time changes while a song plays.
    public int PositionRefreshMs { get; set; } = 1000;
    // A slow check beside the player events, in case one was missed.
    public int ResyncSeconds { get; set; } = 10;
    // How often the song time is saved while playing. 0 saves only on play, pause, seek and song change.
    public int SongSaveIntervalSeconds { get; set; } = 10;
    // "Previous" restarts the song after this many seconds, and goes back one song before that.
    public int PreviousRestartSeconds { get; set; } = 3;
}

public sealed class AnimationSettings
{
    public int FrameMs { get; set; } = 32;
    // How the waves of the sliders look, in percent. 100 is the calm wave they come with.
    public int WaveSpeedPercent { get; set; } = 100;
    public int WaveHeightPercent { get; set; } = 100;
    public int WaveCountPercent { get; set; } = 100;
    // In radians per second.
    public double SettingsWaveSpeed { get; set; } = 1.1;
}

public sealed class DeveloperSettings
{
    public bool IsDeveloperConsoleEnabled { get; set; }
    public const int MinKeepMinutes = 10;
    public const int MaxKeepMinutes = 24 * 60;

    // How old saved pages and playlists can get before YouTube is asked again.
    public int PageCacheStaleMinutes { get; set => field = Math.Clamp(value, MinKeepMinutes, MaxKeepMinutes); } = MinKeepMinutes;
    public int KeepAliveIntervalSeconds { get; set; } = 12;
}

public sealed class HomeSettings
{
    public const string DefaultEmptyText = "nothing there yet (´｡• ᵕ •｡`)";
    public const string DefaultErrorText = "sowwy, we couwdnt load the pawge (╥﹏╥)";

    public string GreetingTemplate { get; set; } = "haii {user} (´꒳`)";
    // Shown on pages without anything in them, and on pages that did not load.
    public string EmptyText { get; set; } = DefaultEmptyText;
    public string ErrorText { get; set; } = DefaultErrorText;
    public bool ShowHomePlaylists { get; set; } = true;
    public bool ShowRecommendations { get; set; } = true;
    // Shows the picture from HomePicture instead of the channel banner.
    public bool IsOwnPictureShown { get; set; }
    // From 0 (invisible) to 1.
    public double PictureOpacity { get; set; } = 1;
    public double ChannelPictureOpacity { get; set; } = 0.15;
}

public sealed class WindowSettings
{
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 800;
    public int MinWidth { get; set; } = 960;
    public int MinHeight { get; set; } = 640;
    public string Theme { get; set; } = "light";
    public bool IsAcrylicEnabled { get; set; }
    public string FontFamily { get; set; } = "Outfit";
    public string HoverMotion { get; set; } = "scale";
    // 0 lets every hover motion keep its own time.
    public int HoverDurationMs { get; set; }
    public string SliderHandle { get; set; } = "petal-4";
    public bool IsTaskbarPlayerEnabled { get; set; } = true;
}

public sealed class DiscordRichPresenceSettings
{
    public bool IsEnabledByDefault { get; set; } = true;
    public string ApplicationId { get; set; } = "1423945613116051586";
    public string LargeImageKeyListening { get; set; } = "leaf_listening";
    public string WatchButtonText { get; set; } = "watch 🍃";
    public string ListenButtonText { get; set; } = "listen 🍃";
    public string CustomButtonText { get; set; } = "download 🌿";
    public string CustomButtonUrl { get; set; } = "https://github.com/mntbliss/leaftube-/releases/latest";
    public string IdleStateText { get; set; } = "🌸";
    public string IdleLargeImageText { get; set; } = "🌺";
}

public sealed class YoutubeMusicSettings
{
    public string Url { get; set; } = "https://music.youtube.com";
    public bool IsVideosInsteadOfPicture { get; set; } = true;
    public bool IsAutoplayEnabled { get; set; } = true;
    public RepeatMode RepeatMode { get; set; } = RepeatMode.Off;
    // A level from VideoQuality, or "auto".
    public string PreferredQuality { get; set; } = VideoQuality.Default;
    public double VolumeLevel { get; set; } = 0.5;
    public bool IsMuted { get; set; }
    public bool IsQueueAutoscrollEnabled { get; set; } = true;
    public int QueueAutoscrollResumeSeconds { get; set; } = 5;
}

public sealed class NowPlaying
{
    public string Title { get; set; } = "";
    public string Channel { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public string VideoId { get; set; } = "";
    public bool IsVideo { get; set; }
    public double PositionSeconds { get; set; }
    public double DurationSeconds { get; set; }
    public bool IsPaused { get; set; } = true;
    public bool IsWaiting { get; set; }
    public bool HasEnded { get; set; }
    public double? VolumeLevel { get; set; }
    public bool? IsMuted { get; set; }
    public bool IsLiked { get; set; }
    // The address that friends open from Discord, with the playlist it is played from.
    public string WatchUrl { get; set; } = "";
}

public sealed class HomeShelf
{
    public string Title { get; set; } = "";
    public List<HomeCard> Cards { get; set; } = [];
}

public sealed class HomeCard
{
    // Two cards in the library do something instead of opening a page.
    public const string ShuffleKind = "shuffle";
    public const string NewPlaylistKind = "new-playlist";

    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public string Href { get; set; } = "";
    public string ChannelHref { get; set; } = "";
    public string MediaKind { get; set; } = "";
    public string VideoId { get; set; } = "";
    // This place in a playlist. A song that is in it twice has two of them.
    public string SetVideoId { get; set; } = "";
    // Whether it is in the library's songs. Null when YouTube did not say it.
    public bool? IsSavedSong { get; set; }
}

public sealed class LeafProtocolParseResult
{
    public string TargetUrl { get; set; } = "";
    public int Seconds { get; set; }
    // When the song began for the person who shared it, in unix seconds. Null when the link has a fixed place.
    public long? StartedAt { get; set; }

    // Where that person is in the song now.
    public double PositionAt(DateTimeOffset now) => StartedAt is { } start ? Math.Max(0, now.ToUnixTimeMilliseconds() / 1000.0 - start) : Seconds;
}

public sealed class DiscordActivity
{
    public string Details { get; set; } = "";
    public string State { get; set; } = "";
    public string LargeImageKey { get; set; } = "";
    public string? LargeImageText { get; set; }
    public long StartTimestamp { get; set; }
    public long EndTimestamp { get; set; }
    public bool IsPaused { get; set; }
    public List<DiscordActivityButton>? Buttons { get; set; }
}

public sealed class DiscordActivityButton
{
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
}
