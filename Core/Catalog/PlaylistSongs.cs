namespace leaftube.Core.Catalog;

// Knows which songs are in the account's playlists. YouTube does not reliably say it when it lists the playlists.
// Each playlist is read once and kept for a while, so changing songs does not load it again.
internal sealed class PlaylistSongs(InnerTubeCatalogService catalog)
{
    private const int LoadsAtOnce = 3;
    private static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(15);

    private readonly SemaphoreSlim loads = new(LoadsAtOnce);
    private readonly Dictionary<string, (Task<HashSet<string>> VideoIds, DateTime StartedUtc)> playlists = [];

    public async Task<bool> ContainsAsync(string playlistId, string videoId)
    {
        if (!playlists.TryGetValue(playlistId, out var entry) || entry.VideoIds.IsFaulted || entry.VideoIds.IsCanceled || DateTime.UtcNow - entry.StartedUtc > KeepFor)
            playlists[playlistId] = entry = (LoadAsync(playlistId), DateTime.UtcNow);
        return (await entry.VideoIds).Contains(videoId);
    }

    // After a song was added or removed here.
    public void Set(string playlistId, string videoId, bool include)
    {
        if (!playlists.TryGetValue(playlistId, out var entry)) return;
        // A list that is still loading may or may not have the change, so it is read again next time.
        if (!entry.VideoIds.IsCompletedSuccessfully) playlists.Remove(playlistId);
        else if (include) entry.VideoIds.Result.Add(videoId);
        else entry.VideoIds.Result.Remove(videoId);
    }

    public void Clear() => playlists.Clear();

    private async Task<HashSet<string>> LoadAsync(string playlistId)
    {
        await loads.WaitAsync();
        try
        {
            return await catalog.LoadPlaylistVideoIdsAsync(playlistId);
        }
        finally
        {
            loads.Release();
        }
    }
}
