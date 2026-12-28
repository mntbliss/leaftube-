namespace leaftube.Core.Settings;

// The folder for everything the app keeps on this computer.
internal static class AppFolder
{
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "leaftube");

    public static string PathOf(string name) => Path.Combine(Root, name);
}
