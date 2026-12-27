using System.Text.Json;
using leaftube.Models;

namespace leaftube.Core.Playback;

// Remembers the current song on disk, so the app can offer it again after a quit or a crash.
internal sealed class LastPlayedStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube", "last-played.json");

    private LastPlayed? saved;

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

    // Keeps the time only for a stopped song. A playing song is saved from its start. Writes only when something changed.
    public void Track(NowPlaying? nowPlaying, bool isStopping = false)
    {
        if (string.IsNullOrWhiteSpace(nowPlaying?.VideoId)) return;
        var keepsTime = (nowPlaying.IsPaused || isStopping) && !nowPlaying.HasEnded;
        var current = new LastPlayed(
            nowPlaying.VideoId,
            nowPlaying.Title ?? "",
            nowPlaying.Channel ?? "",
            keepsTime ? WholeSeconds(nowPlaying.PositionSeconds) : 0,
            WholeSeconds(nowPlaying.DurationSeconds));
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
