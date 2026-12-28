namespace leaftube.Core.Catalog;

// Knows which songs are in the account's playlists. YouTube does not reliably say it when it lists the playlists.
// Each playlist is read once, and then kept in the saved library.
internal sealed class PlaylistSongs(InnerTubeCatalogService catalog, SavedLibrary library)
{
    private const int LoadsAtOnce = 3;

    private readonly SemaphoreSlim loads = new(LoadsAtOnce);
    private readonly Dictionary<string, Task<HashSet<string>>> pending = [];

    public async Task<bool> ContainsAsync(string playlistId, string videoId)
    {
        if (library.Songs.TryGetValue(playlistId, out var songs)) return songs.VideoIds.Contains(videoId);
        if (!pending.TryGetValue(playlistId, out var load))
            pending[playlistId] = load = LoadAsync(playlistId);
        try
        {
            var videoIds = await load;
            // Not when it was changed or the account was closed meanwhile.
            if (pending.GetValueOrDefault(playlistId) == load && !library.Songs.ContainsKey(playlistId))
            {
                library.Songs[playlistId] = new PlaylistContent(DateTime.UtcNow, library.CardTextOf(playlistId), videoIds);
                library.Save();
            }
            return videoIds.Contains(videoId);
        }
        finally
        {
            if (pending.GetValueOrDefault(playlistId) == load) pending.Remove(playlistId);
        }
    }

    // After a song was added or removed here.
    public void Set(string playlistId, string videoId, bool include)
    {
        // A list that is still loading may or may not have the change, so it is read again next time.
        pending.Remove(playlistId);
        library.ChangeSongs(playlistId, videoId, include);
    }

    public void Clear() => pending.Clear();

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
