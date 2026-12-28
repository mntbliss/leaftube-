using System.Diagnostics;

namespace leaftube.Core.Playback;

// Counts the song time inside the app. The player corrects it only when something happens: play, pause, seek, new song.
internal sealed class PlaybackClock
{
    private readonly Stopwatch sinceStart = new();
    private double startSeconds;

    public double DurationSeconds { get; private set; }
    public bool IsRunning => sinceStart.IsRunning;
    public bool HasReachedEnd => DurationSeconds > 0 && PositionSeconds >= DurationSeconds;
    public double Fraction => DurationSeconds > 0 ? PositionSeconds / DurationSeconds : 0;

    public double PositionSeconds
    {
        get
        {
            var position = startSeconds + sinceStart.Elapsed.TotalSeconds;
            return DurationSeconds > 0 ? Math.Min(position, DurationSeconds) : position;
        }
    }

    public void Set(double positionSeconds, double durationSeconds, bool isRunning)
    {
        startSeconds = SafeSeconds(positionSeconds);
        DurationSeconds = SafeSeconds(durationSeconds);
        if (isRunning) sinceStart.Restart();
        else sinceStart.Reset();
    }

    public void MoveTo(double positionSeconds) => Set(positionSeconds, DurationSeconds, IsRunning);

    // Time left until the position reaches the next full step, so the shown second changes exactly on time.
    public TimeSpan UntilNext(TimeSpan step) => step - TimeSpan.FromTicks(TimeSpan.FromSeconds(PositionSeconds).Ticks % step.Ticks);

    private static double SafeSeconds(double seconds) => double.IsFinite(seconds) ? Math.Max(0, seconds) : 0;
}
