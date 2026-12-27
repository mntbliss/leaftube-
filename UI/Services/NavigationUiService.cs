using leaftube.Models;

namespace leaftube.UI.Services;

internal sealed class NavigationUiService
{
    private readonly InnerTubeCatalogService catalog;
    private readonly PageCacheService cache;

    public NavigationUiService(InnerTubeCatalogService catalog, PageCacheService cache)
    {
        this.catalog = catalog;
        this.cache = cache;
    }

    public async Task<CatalogPage> LoadAsync(string section, string url, string searchTab, string cacheKey, bool forceRefresh)
    {
        if (!forceRefresh && cache.TryGet(cacheKey, out var cached, out _) && HasContent(cached))
            return cached;
        var page = await catalog.LoadPageAsync(url, searchTab);
        page.RequestedHref = url;
        if (HasContent(page))
            cache.Set(cacheKey, page);
        return page;
    }

    public static bool HasContent(CatalogPage page) =>
        page.Shelves.Any(shelf => shelf.Cards.Count > 0)
        || page.Tracks.Count > 0
        || (string.Equals(page.Kind, "profile", StringComparison.OrdinalIgnoreCase)
            && (!string.IsNullOrWhiteSpace(page.Title) || !string.IsNullOrWhiteSpace(page.AvatarUrl)));
}
