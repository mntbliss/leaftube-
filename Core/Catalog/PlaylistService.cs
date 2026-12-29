using System.Text.Json;

namespace leaftube.Core.Catalog;

internal sealed class PlaylistOption(string id, string title, bool hasSong)
{
    public string Id { get; } = id;
    public string Title { get; set; } = title;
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

// What YouTube said to a change of a playlist. Refusal is null when it worked, and can be empty when YouTube gave no reason.
// SetVideoId is the place of an added song.
internal sealed record PlaylistEdit(string? Refusal, string SetVideoId);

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

    // A new empty playlist. The privacy is an id of PlaylistPrivacy. Returns its id, which is empty when YouTube did not send it.
    public async Task<string> CreateAsync(string title, string privacy)
    {
        using var document = await client.PostAsync("playlist/create", new Dictionary<string, object?>
        {
            ["title"] = title,
            ["privacyStatus"] = privacy,
        });
        return document.RootElement.TryGetProperty("playlistId", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() ?? "" : "";
    }

    // False when YouTube answered but refused it. It does not always send a status when it worked.
    public async Task<bool> DeleteAsync(string playlistId)
    {
        using var document = await client.PostAsync("playlist/delete", new Dictionary<string, object?> { ["playlistId"] = playlistId });
        return !document.RootElement.TryGetProperty("status", out var status)
            || status.ValueKind != JsonValueKind.String
            || status.GetString() == "STATUS_SUCCEEDED";
    }

    public Task<PlaylistEdit> SetAsync(string playlistId, string videoId, bool include) => EditAsync(playlistId, include
        ? new() { ["action"] = "ACTION_ADD_VIDEO", ["addedVideoId"] = videoId }
        : new() { ["action"] = "ACTION_REMOVE_VIDEO_BY_VIDEO_ID", ["removedVideoId"] = videoId });

    // The answer is a refusal, or null.
    public async Task<string?> RenameAsync(string playlistId, string title) =>
        (await EditAsync(playlistId, new() { ["action"] = "ACTION_SET_PLAYLIST_NAME", ["playlistName"] = title })).Refusal;

    // Puts a song in front of another one. Without the other one it goes to the end. The answer is a refusal, or null.
    public async Task<string?> MoveAsync(string playlistId, string setVideoId, string beforeSetVideoId)
    {
        var action = new Dictionary<string, string> { ["action"] = "ACTION_MOVE_VIDEO_BEFORE", ["setVideoId"] = setVideoId };
        if (beforeSetVideoId.Length > 0) action["movedSetVideoIdSuccessor"] = beforeSetVideoId;
        return (await EditAsync(playlistId, action)).Refusal;
    }

    private async Task<PlaylistEdit> EditAsync(string playlistId, Dictionary<string, string> action)
    {
        using var document = await client.PostAsync("browse/edit_playlist", new Dictionary<string, object?>
        {
            ["playlistId"] = playlistId,
            ["actions"] = new[] { action },
        });
        var isDone = document.RootElement.TryGetProperty("status", out var status)
            && status.ValueKind == JsonValueKind.String
            && status.GetString() == "STATUS_SUCCEEDED";
        return new PlaylistEdit(isDone ? null : InnerTubeParser.ParseRefusal(document), InnerTubeParser.ParseAddedPlace(document));
    }
}
