using System.Text.Json;

namespace leaftube.Core.Session;

public sealed record OwnPlaylist(string Id, string Title);

// The songs of one playlist. CardText is what the library said about it then, like "99 songs".
public sealed record PlaylistContent(DateTime LoadedUtc, string CardText, HashSet<string> VideoIds);

// What YouTube told about the signed-in account: its name, its playlists and their songs. It is asked at most once per start,
// and not at all when the copy in this file is new enough. What the user changes in the app is changed here too.
internal sealed class SavedLibrary(string filePath)
{
    // A swap of two songs somewhere else does not change the number of songs, so a playlist is not trusted forever.
    private static readonly TimeSpan KeepSongsFor = TimeSpan.FromDays(1);

    private Content content = Read(filePath);

    // False until it is known that the copy is new enough, or a new one was loaded.
    public bool IsReady { get; private set; }

    // The account that was used last. Not signed in yet, because only the YouTube page knows that.
    public AccountSession LastSession => new(false, content.Index, content.PageId);
    public AccountInfo Account => content.Account;
    public List<HomeCard> Playlists => IsReady ? content.Playlists : [];
    public Dictionary<string, PlaylistContent> Songs => content.Songs;

    // The playlists that songs can be added to. Null when they were not asked yet.
    public List<OwnPlaylist>? OwnPlaylists
    {
        get => IsReady ? content.OwnPlaylists : null;
        set
        {
            content.OwnPlaylists = value;
            Save();
        }
    }

    public bool TryUseSaved(AccountSession session, TimeSpan keepFor)
    {
        IsReady = content.Account.Name.Length > 0 && content.Index == session.Index && content.PageId == session.PageId
            && DateTime.UtcNow - content.LoadedUtc < keepFor;
        return IsReady;
    }

    // Playlists that still have the same number of songs keep them, so only the changed ones are read again.
    public void Replace(AccountSession session, AccountInfo account, List<HomeCard> playlists)
    {
        var now = DateTime.UtcNow;
        content = new Content
        {
            Index = session.Index,
            PageId = session.PageId,
            LoadedUtc = now,
            Account = account,
            Playlists = playlists,
            Songs = content.Songs.Where(songs => SongCount.IsIn(songs.Value.CardText)
                && songs.Value.CardText == CardTextIn(playlists, songs.Key)
                && now - songs.Value.LoadedUtc < KeepSongsFor).ToDictionary(),
        };
        IsReady = true;
        Save();
    }

    public string CardTextOf(string playlistId) => CardTextIn(content.Playlists, playlistId);

    // Call Save after it.
    public void AddPlaylist(HomeCard card)
    {
        RemovePlaylist(YoutubeUrlHelper.ReadPlaylistId(card.Href));
        InsertCard(content.Playlists, card);
    }

    public void RemovePlaylist(string playlistId) =>
        content.Playlists.RemoveAll(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId);

    public void RenamePlaylist(string playlistId, string title)
    {
        foreach (var card in content.Playlists.Where(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId)) card.Title = title;
        if (content.OwnPlaylists?.FindIndex(playlist => playlist.Id == playlistId) is { } index and >= 0)
            content.OwnPlaylists[index] = new OwnPlaylist(playlistId, title);
        Save();
    }

    // The newest one comes first, after the cards that always stay in front.
    public static void InsertCard(List<HomeCard> cards, HomeCard card) => cards.Insert(cards.FindLastIndex(other =>
        other.MediaKind is CardKind.Shuffle or CardKind.NewPlaylist
        || YoutubeUrlHelper.ReadPlaylistId(other.Href) == PlaylistService.LikedMusicId) + 1, card);

    // After a song was added or removed here.
    public void ChangeSongs(string playlistId, string videoId, bool include)
    {
        foreach (var card in content.Playlists.Where(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId))
            card.Subtitle = SongCount.Add(card.Subtitle, include ? 1 : -1);
        if (Songs.TryGetValue(playlistId, out var songs))
        {
            if (include) songs.VideoIds.Add(videoId);
            else songs.VideoIds.Remove(videoId);
            Songs[playlistId] = songs with { CardText = CardTextOf(playlistId) };
        }
        Save();
    }

    public void Clear()
    {
        content = new Content();
        IsReady = false;
        Save();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(filePath, JsonSerializer.Serialize(content));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write("saved library", exception);
        }
    }

    private static string CardTextIn(List<HomeCard> cards, string playlistId) =>
        cards.Find(card => YoutubeUrlHelper.ReadPlaylistId(card.Href) == playlistId)?.Subtitle ?? "";

    private static Content Read(string filePath)
    {
        try
        {
            return File.Exists(filePath) ? JsonSerializer.Deserialize<Content>(File.ReadAllText(filePath)) ?? new Content() : new Content();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Content();
        }
    }

    private sealed class Content
    {
        public string Index { get; set; } = "0";
        public string PageId { get; set; } = "";
        public DateTime LoadedUtc { get; set; }
        public AccountInfo Account { get; set; } = AccountInfo.None;
        public List<HomeCard> Playlists { get; set; } = [];
        public List<OwnPlaylist>? OwnPlaylists { get; set; }
        public Dictionary<string, PlaylistContent> Songs { get; set; } = [];
    }
}
