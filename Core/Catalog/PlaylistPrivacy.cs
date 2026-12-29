namespace leaftube.Core.Catalog;

// Who can open a playlist. The ids are the ones of YouTube.
internal static class PlaylistPrivacy
{
    public const string Private = "PRIVATE";
    public const string Linked = "UNLISTED";
    public const string Public = "PUBLIC";

    // The first one is chosen when a playlist is made.
    public static readonly (string Id, string Name)[] Choices =
    [
        (Private, "private, only for you (´꒳`)"),
        (Linked, "linked, for ppl with the link (っ´ω`)っ"),
        (Public, "public, the world can see it ヽ(´▽`)ノ"),
    ];
}
