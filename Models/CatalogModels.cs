namespace leaftube.Models;

public sealed class CatalogPage
{
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public string Href { get; set; } = "";
    public string RequestedHref { get; set; } = "";
    public string BannerUrl { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    // Numbers of a channel, like "46.9M subscribers".
    public List<string> Stats { get; set; } = [];
    public string AccountName { get; set; } = "";
    public List<HomeCard> HomePlaylists { get; set; } = [];
    public bool IsSubscribed { get; set; }
    // What saving this playlist or album, and subscribing to this channel, is sent for.
    public string PlaylistId { get; set; } = "";
    public string ChannelId { get; set; } = "";
    // A playlist of the signed-in account. It cannot be saved, because it is always in the library.
    public bool IsOwnPlaylist { get; set; }
    // An id of PlaylistPrivacy. Only known for own playlists.
    public string Privacy { get; set; } = "";
    // Asks YouTube for the next part of a long list, on a channel page for more uploads. Empty when there is no more.
    public string NextToken { get; set; } = "";
    public bool IsSaved { get; set; }
    public bool IsLiked { get; set; }
    public List<HomeShelf> Shelves { get; set; } = [];
    public List<CatalogTrack> Tracks { get; set; } = [];
    // What a channel has uploaded, newest first. YouTube Music does not have this list, so it comes from youtube.com.
    public List<HomeCard> Uploads { get; set; } = [];
    public List<CatalogTab> Tabs { get; set; } = [];
}

// Whether a song is in the library's songs, and the keys YouTube wants back to change that.
public sealed record SongSaving(bool IsSaved, string AddToken, string RemoveToken);

// How the signed-in account has a song. IsLiked is null when YouTube did not say it.
// Saving is null when YouTube does not offer to save it, like for most ordinary videos.
public sealed record SongState(bool? IsLiked, SongSaving? Saving, List<ArtistLink> Artists);

// The next part of a long playlist or library page.
public sealed record CatalogMore(List<HomeCard> Cards, List<CatalogTrack> Tracks, string NextToken);

public sealed class CatalogTab
{
    public string Title { get; set; } = "";
    public bool Selected { get; set; }
}

public sealed class CatalogTrack
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string ThumbnailUrl { get; set; } = "";
    public string Href { get; set; } = "";
    public string ChannelHref { get; set; } = "";
    public string Duration { get; set; } = "";
    // This place in a playlist. A song that is in it twice has two of them.
    public string SetVideoId { get; set; } = "";
    // Whether it is in the library's songs. Null when YouTube did not say it.
    public bool? IsSavedSong { get; set; }
    // Only known for songs of the queue.
    public List<ArtistLink> Artists { get; set; } = [];
}

// One artist of a song. The channel is empty when YouTube has no page for it.
public sealed record ArtistLink(string Name, string ChannelId);

public sealed class NativeRoute
{
    public string Section { get; set; } = PageKind.Home;
    public string Url { get; set; } = MusicUrl.Home;
}
