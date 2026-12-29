namespace leaftube.Core.Catalog;

// Who can open a playlist. The ids are the ones of YouTube.
internal static class PlaylistPrivacy
{
    public const string Default = "PRIVATE";

    public static readonly (string Id, string Name)[] Choices =
    [
        (Default, "private, only for you (´꒳`)"),
        ("UNLISTED", "linked, for ppl with the link (っ´ω`)っ"),
        ("PUBLIC", "public, the world can see it ٩(◕‿◕)۶"),
    ];
}
