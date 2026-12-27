using leaftube.Models;

namespace leaftube.UI.Services;

internal sealed class QueueUiService
{
    private readonly InnerTubeCatalogService catalog;

    public QueueUiService(InnerTubeCatalogService catalog)
    {
        this.catalog = catalog;
    }

    public Task<List<CatalogTrack>> LoadAsync(string videoId) => catalog.LoadRadioQueueAsync(videoId);
}
