namespace leaftube.Core.Catalog;

internal static class CatalogTitleHelper
{
    public static bool IsVideoIdTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        var trimmed = title.Trim();
        if (trimmed.Length != 11) return false;
        return trimmed.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '-');
    }

    public static bool HasRealTitle(string? title) => !IsVideoIdTitle(title);
}
