using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class PlaylistOption(string id, string title, bool hasSong)
{
    public string Id { get; } = id;
    public string Title { get; } = title;
    public bool HasSong { get; set; } = hasSong;
}

// The account's own playlists, and adding or removing one song. Needs a signed-in account.
internal sealed class PlaylistService(InnerTubeClient client)
{
    // "Liked music" is changed with the like button, not as a playlist.
    private const string LikedMusicId = "LM";

    public async Task<List<PlaylistOption>> LoadAsync(string videoId)
    {
        using var document = await client.PostAsync("playlist/get_add_to_playlist", new Dictionary<string, object?>
        {
            ["videoIds"] = new[] { videoId },
        });
        return InnerTubeParser.ParsePlaylistOptions(document).Where(option => option.Id != LikedMusicId).ToList();
    }

    public async Task<bool> SetAsync(string playlistId, string videoId, bool include)
    {
        object action = include
            ? new { action = "ACTION_ADD_VIDEO", addedVideoId = videoId }
            : new { action = "ACTION_REMOVE_VIDEO_BY_VIDEO_ID", removedVideoId = videoId };
        using var document = await client.PostAsync("browse/edit_playlist", new Dictionary<string, object?>
        {
            ["playlistId"] = playlistId,
            ["actions"] = new[] { action },
        });
        return document.RootElement.TryGetProperty("status", out var status)
            && status.ValueKind == JsonValueKind.String
            && status.GetString() == "STATUS_SUCCEEDED";
    }
}
