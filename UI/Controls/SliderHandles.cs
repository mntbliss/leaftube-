namespace leaftube;

internal sealed record SliderHandle(string Name, string Icon);

// The shapes a slider handle can have. The name is saved in the settings, the icon is a file in Assets/icons/svg.
internal static class SliderHandles
{
    private const string DefaultName = "petal-4";
    private const int PetalCount = 14;

    public static readonly IReadOnlyList<SliderHandle> All =
    [
        new("leaf", "leaves"),
        new("logo", "icon"),
        new("star", "star-bright"),
        new("heart", "like"),
        new("sun", "theme"),
        new("moon", "theme-dark"),
        .. Enumerable.Range(1, PetalCount).Select(number => new SliderHandle($"petal-{number}", $"petal-{number}")),
    ];

    public static SliderHandle Current { get; private set; } = Find(DefaultName)!;

    public static void Select(string? name) =>
        Current = Find(name) ?? Find(DefaultName)!;

    private static SliderHandle? Find(string? name) =>
        All.FirstOrDefault(handle => string.Equals(handle.Name, name, StringComparison.OrdinalIgnoreCase));
}
