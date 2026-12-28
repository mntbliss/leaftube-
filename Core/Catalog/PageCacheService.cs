using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class PageCacheService
{
    private const int MaxNameLength = 130;
    private static readonly TimeSpan KeepFilesFor = TimeSpan.FromDays(30);

    private readonly Dictionary<string, CacheEntry> memory = new(StringComparer.OrdinalIgnoreCase);
    private readonly string cacheDirectory;
    private readonly JsonSerializerOptions jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private int staleMinutes = DeveloperSettings.MinKeepMinutes;

    // A saved page that is older is asked again when it is opened, but only once per start of the app.
    public void SetStaleMinutes(int minutes) => staleMinutes = minutes;

    public PageCacheService()
    {
        cacheDirectory = AppFolder.PathOf("cache");
        Directory.CreateDirectory(cacheDirectory);
        _ = Task.Run(DeleteOldFiles);
    }

    // Pages that were not loaded for a long time, and the ones of older versions of the app.
    private void DeleteOldFiles()
    {
        try
        {
            foreach (var file in Directory.GetFiles(cacheDirectory, "*.json").Where(file => DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > KeepFilesFor))
                File.Delete(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write("old saved pages", exception);
        }
    }

    public bool TryGet(string key, out CatalogPage page, out bool isStale)
    {
        page = new CatalogPage();
        isStale = true;
        if (memory.TryGetValue(key, out var memoryEntry))
        {
            page = memoryEntry.Page;
            isStale = memoryEntry.IsStale;
            return true;
        }

        var path = PathFor(key);
        if (!File.Exists(path)) return false;
        try
        {
            var loaded = JsonSerializer.Deserialize<CatalogPage>(File.ReadAllText(path), jsonOptions);
            if (loaded is null) return false;
            var stale = DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromMinutes(staleMinutes);
            memory[key] = new CacheEntry(loaded, stale);
            page = loaded;
            isStale = stale;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Set(string key, CatalogPage page)
    {
        memory[key] = new CacheEntry(page, false);
        try
        {
            File.WriteAllText(PathFor(key), JsonSerializer.Serialize(page));
        }
        catch
        {
        }
    }

    public void Invalidate(string key)
    {
        memory.Remove(key);
        try
        {
            var path = PathFor(key);
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
        }
    }

    // Changes the saved copy of a page, which stays as old as it was.
    public void Change(string key, Action<CatalogPage> change)
    {
        if (TryGet(key, out var page, out _)) ChangeFile(PathFor(key), page, change);
    }

    // Changes every saved copy of a playlist's page.
    public void ChangePlaylist(string playlistId, Action<CatalogPage> change)
    {
        var opened = memory.Where(entry => entry.Key.Contains("list=" + playlistId, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(entry => PathFor(entry.Key), entry => entry.Value.Page, StringComparer.OrdinalIgnoreCase);
        foreach (var (path, page) in opened) ChangeFile(path, page, change);
        foreach (var path in PlaylistFiles(playlistId).Where(path => !opened.ContainsKey(path)))
        {
            try
            {
                if (JsonSerializer.Deserialize<CatalogPage>(File.ReadAllText(path), jsonOptions) is { } page) ChangeFile(path, page, change);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                ErrorLog.Write("saved playlist page", exception);
            }
        }
    }

    private static void ChangeFile(string path, CatalogPage page, Action<CatalogPage> change)
    {
        change(page);
        try
        {
            var savedUtc = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.UtcNow;
            File.WriteAllText(path, JsonSerializer.Serialize(page));
            File.SetLastWriteTimeUtc(path, savedUtc);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write("saved page", exception);
        }
    }

    private string[] PlaylistFiles(string playlistId) => Directory.GetFiles(cacheDirectory, "*list=" + playlistId + "*.json");

    // Every saved copy of a playlist's page, whichever way it was opened.
    public void InvalidatePlaylist(string playlistId)
    {
        var part = "list=" + playlistId;
        foreach (var key in memory.Keys.Where(key => key.Contains(part, StringComparison.OrdinalIgnoreCase)).ToList())
            Invalidate(key);
        try
        {
            foreach (var file in PlaylistFiles(playlistId))
                File.Delete(file);
        }
        catch
        {
        }
    }

    public void InvalidateAll()
    {
        memory.Clear();
        try
        {
            if (Directory.Exists(cacheDirectory))
            {
                foreach (var file in Directory.GetFiles(cacheDirectory, "*.json"))
                    File.Delete(file);
            }
        }
        catch
        {
        }
    }

    private string PathFor(string key)
    {
        var safe = string.Join("_", key.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        // Long enough for the id of a playlist, which its files are found by.
        if (safe.Length > MaxNameLength)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
            safe = safe[..MaxNameLength] + "_" + hash[..16];
        }
        return Path.Combine(cacheDirectory, safe + ".json");
    }

    private sealed record CacheEntry(CatalogPage Page, bool IsStale);
}
