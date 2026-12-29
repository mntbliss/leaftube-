namespace leaftube.Models;

// Names that are used in many files. A typo in one of these is an error when the app is built, and in a text it is not.

// The pages of the app.
public static class PageKind
{
    public const string Home = "home";
    public const string Explore = "explore";
    public const string Library = "library";
    public const string Search = "search";
    public const string Profile = "profile";
    public const string Player = "player";
    public const string Settings = "settings";
    public const string Playlist = "playlist";
    public const string Album = "album";
    // A page that is none of the others, or a playlist or album before it is known which one.
    public const string Detail = "detail";
}

// What a card opens.
public static class CardKind
{
    public const string Song = "song";
    public const string Video = "video";
    public const string Playlist = "playlist";
    public const string Album = "album";
    // Two cards in the library do something instead of opening a page.
    public const string Shuffle = "shuffle";
    public const string NewPlaylist = "new-playlist";
}

// The tabs of the library, the search and a channel. They are also the texts on the buttons.
public static class PageTab
{
    public const string All = "all";
    public const string Songs = "songs";
    public const string Videos = "videos";
    public const string Albums = "albums";
    public const string Artists = "artists";
    public const string Playlists = "playlists";
}

// The addresses of YouTube Music. The ones that end with / or = need an id behind them.
public static class MusicUrl
{
    public const string Site = "https://music.youtube.com";
    public const string Home = Site + "/";
    public const string Explore = Site + "/explore";
    public const string Library = Site + "/library/";
    public const string Browse = Site + "/browse/";
    public const string Channel = Site + "/channel/";
    public const string Watch = Site + "/watch?v=";
    public const string Playlist = Site + "/playlist?list=";
    public const string Search = Site + "/search?q=";
}
