namespace leaftube.Core.Diagnostics;

internal static class ErrorLog
{
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube");

    private static readonly string LogPath = Path.Combine(LogDirectory, "error.log");

    public static void Write(string context, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(LogPath, $"{DateTime.UtcNow:o} {context} {exception}{Environment.NewLine}");
        }
        catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
        {
            // Logging must never take the app down.
        }
    }
}
