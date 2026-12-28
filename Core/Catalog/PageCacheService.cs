using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class PageCacheService
{
    private readonly Dictionary<string, CacheEntry> memory = new(StringComparer.OrdinalIgnoreCase);
    private readonly string cacheDirectory;
    private readonly JsonSerializerOptions jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private int staleMinutes = 20;

    public void SetStaleMinutes(int minutes) => staleMinutes = Math.Max(0, minutes);

    public PageCacheService()
    {
        cacheDirectory = AppFolder.PathOf("cache");
        Directory.CreateDirectory(cacheDirectory);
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
            var stale = staleMinutes <= 0 || DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromMinutes(staleMinutes);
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

    // Every saved copy of a playlist's page, whichever way it was opened.
    public void InvalidatePlaylist(string playlistId)
    {
        var part = "list=" + playlistId;
        foreach (var key in memory.Keys.Where(key => key.Contains(part, StringComparison.OrdinalIgnoreCase)).ToList())
            Invalidate(key);
        try
        {
            foreach (var file in Directory.GetFiles(cacheDirectory, "*" + part + "*.json"))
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
        if (safe.Length > 80)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
            safe = safe[..80] + "_" + hash[..16];
        }
        return Path.Combine(cacheDirectory, safe + ".json");
    }

    private sealed record CacheEntry(CatalogPage Page, bool IsStale);
}
