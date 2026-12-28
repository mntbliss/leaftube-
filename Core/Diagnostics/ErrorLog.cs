namespace leaftube.Core.Diagnostics;

internal static class ErrorLog
{
    private const long MaxBytes = 1024 * 1024;

    private static readonly string LogPath = AppFolder.PathOf("error.log");
    // The errors before those, so the log never gets bigger than two files.
    private static readonly string OlderLogPath = AppFolder.PathOf("error-older.log");

    public static void Write(string context, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            if (new FileInfo(LogPath) is { Exists: true, Length: > MaxBytes }) File.Move(LogPath, OlderLogPath, overwrite: true);
            File.AppendAllText(LogPath, $"{DateTime.UtcNow:o} {context} {exception}{Environment.NewLine}");
        }
        catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
        {
            // Logging must never take the app down.
        }
    }
}
