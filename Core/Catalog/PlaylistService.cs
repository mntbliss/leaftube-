using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class PlaylistOption(string id, string title, bool hasSong)
{
    public string Id { get; } = id;
    public string Title { get; } = title;
    public event Action? HasSongChanged;

    public bool HasSong
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            HasSongChanged?.Invoke();
        }
    } = hasSong;
}

// The account's own playlists, and adding, removing or moving one song. Needs a signed-in account.
internal sealed class PlaylistService(InnerTubeClient client)
{
    // "Liked music" is changed with the like button, not as a playlist.
    public const string LikedMusicId = "LM";

    public async Task<List<PlaylistOption>> LoadAsync(string videoId)
    {
        using var document = await client.PostAsync("playlist/get_add_to_playlist", new Dictionary<string, object?>
        {
            ["videoIds"] = new[] { videoId },
        });
        return InnerTubeParser.ParsePlaylistOptions(document).Where(option => option.Id != LikedMusicId).ToList();
    }

    // A new empty playlist that only this account can see.
    public async Task CreateAsync(string title)
    {
        using var document = await client.PostAsync("playlist/create", new Dictionary<string, object?>
        {
            ["title"] = title,
            ["privacyStatus"] = "PRIVATE",
        });
    }

    // Null when it worked, otherwise what YouTube says about it, which can be empty.
    public Task<string?> SetAsync(string playlistId, string videoId, bool include) => EditAsync(playlistId, include
        ? new() { ["action"] = "ACTION_ADD_VIDEO", ["addedVideoId"] = videoId }
        : new() { ["action"] = "ACTION_REMOVE_VIDEO_BY_VIDEO_ID", ["removedVideoId"] = videoId });

    // Puts a song in front of another one. Without the other one it goes to the end. The answer is like the one of SetAsync.
    public Task<string?> MoveAsync(string playlistId, string setVideoId, string beforeSetVideoId)
    {
        var action = new Dictionary<string, string> { ["action"] = "ACTION_MOVE_VIDEO_BEFORE", ["setVideoId"] = setVideoId };
        if (beforeSetVideoId.Length > 0) action["movedSetVideoIdSuccessor"] = beforeSetVideoId;
        return EditAsync(playlistId, action);
    }

    private async Task<string?> EditAsync(string playlistId, Dictionary<string, string> action)
    {
        using var document = await client.PostAsync("browse/edit_playlist", new Dictionary<string, object?>
        {
            ["playlistId"] = playlistId,
            ["actions"] = new[] { action },
        });
        var isDone = document.RootElement.TryGetProperty("status", out var status)
            && status.ValueKind == JsonValueKind.String
            && status.GetString() == "STATUS_SUCCEEDED";
        return isDone ? null : InnerTubeParser.ParseRefusal(document);
    }
}
