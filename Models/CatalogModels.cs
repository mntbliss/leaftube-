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
    public string AccountName { get; set; } = "";
    public List<HomeCard> HomePlaylists { get; set; } = [];
    public bool IsSubscribed { get; set; }
    public bool IsSaved { get; set; }
    public bool IsLiked { get; set; }
    public List<HomeShelf> Shelves { get; set; } = [];
    public List<CatalogTrack> Tracks { get; set; } = [];
    public List<CatalogTab> Tabs { get; set; } = [];
}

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
}

public sealed class NativeRoute
{
    public string Section { get; set; } = "home";
    public string Url { get; set; } = "https://music.youtube.com/";
}
