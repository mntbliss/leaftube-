using System.Text.Json;
using leaftube.Models;

namespace leaftube.Core.Playback;

// Remembers the current song on disk, so the app can offer it again after a quit or a crash.
internal sealed class LastPlayedStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "last-played.json");

    private LastPlayed? saved;
    private DateTime savedAtUtc;

    public NowPlaying? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            saved = JsonSerializer.Deserialize<LastPlayed>(File.ReadAllText(FilePath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ErrorLog.Write("last played load", exception);
        }
        if (string.IsNullOrWhiteSpace(saved?.VideoId)) return null;
        return new NowPlaying
        {
            VideoId = saved.VideoId,
            Title = saved.Title,
            Channel = saved.Channel,
            PositionSeconds = saved.PositionSeconds,
            DurationSeconds = saved.DurationSeconds,
            IsPaused = true,
        };
    }

    public void TrackEvery(TimeSpan interval, NowPlaying? nowPlaying)
    {
        if (interval > TimeSpan.Zero && DateTime.UtcNow - savedAtUtc >= interval) Track(nowPlaying);
    }

    // Writes only when something changed. A finished song is saved from its start.
    public void Track(NowPlaying? nowPlaying)
    {
        if (string.IsNullOrWhiteSpace(nowPlaying?.VideoId)) return;
        var current = new LastPlayed(
            nowPlaying.VideoId,
            nowPlaying.Title ?? "",
            nowPlaying.Channel ?? "",
            nowPlaying.HasEnded ? 0 : WholeSeconds(nowPlaying.PositionSeconds),
            WholeSeconds(nowPlaying.DurationSeconds));
        savedAtUtc = DateTime.UtcNow;
        if (current == saved) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Write beside the file first, so a crash halfway cannot leave a broken one.
            var temporaryPath = FilePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(current));
            File.Move(temporaryPath, FilePath, overwrite: true);
            saved = current;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write("last played save", exception);
        }
    }

    private static double WholeSeconds(double seconds) => double.IsFinite(seconds) ? Math.Floor(Math.Max(0, seconds)) : 0;

    private sealed record LastPlayed(string VideoId, string Title, string Channel, double PositionSeconds, double DurationSeconds);
}
