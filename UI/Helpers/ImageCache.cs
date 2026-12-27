using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;

namespace leaftube.UI.Helpers;

internal static class ImageCache
{
    private static readonly Dictionary<string, BitmapImage> memory = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Task<BitmapImage?>> inflight = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<BitmapImage?> GetAsync(string? imageUrl, DispatcherQueue dispatcherQueue)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        if (memory.TryGetValue(imageUrl, out var cached)) return cached;
        if (inflight.TryGetValue(imageUrl, out var pending)) return await pending;

        var loadTask = LoadCoreAsync(imageUrl, dispatcherQueue, allowFallbacks: true);
        inflight[imageUrl] = loadTask;
        try
        {
            var bitmap = await loadTask;
            if (bitmap is not null) memory[imageUrl] = bitmap;
            return bitmap;
        }
        finally
        {
            inflight.Remove(imageUrl);
        }
    }

    public static async Task<BitmapImage?> GetExactAsync(string? imageUrl, DispatcherQueue dispatcherQueue)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        if (memory.TryGetValue(imageUrl, out var cached)) return cached;
        if (inflight.TryGetValue(imageUrl, out var pending)) return await pending;

        var loadTask = LoadCoreAsync(imageUrl, dispatcherQueue, allowFallbacks: false);
        inflight[imageUrl] = loadTask;
        try
        {
            var bitmap = await loadTask;
            if (bitmap is not null) memory[imageUrl] = bitmap;
            return bitmap;
        }
        finally
        {
            inflight.Remove(imageUrl);
        }
    }

    public static void Prefetch(IEnumerable<string?> imageUrls, DispatcherQueue dispatcherQueue)
    {
        foreach (var imageUrl in imageUrls.Where(url => !string.IsNullOrWhiteSpace(url)).Distinct(StringComparer.OrdinalIgnoreCase).Take(24))
            _ = GetAsync(imageUrl, dispatcherQueue);
    }

    private static async Task<BitmapImage?> LoadCoreAsync(string imageUrl, DispatcherQueue dispatcherQueue, bool allowFallbacks)
    {
        byte[]? bytes = null;
        var candidates = allowFallbacks ? ImageFallbackHelper.BuildFallbacks(imageUrl) : [imageUrl];
        foreach (var candidate in candidates)
        {
            bytes = await RemoteImageHelper.LoadBytesAsync(candidate);
            if (bytes is not null && bytes.Length >= 32) break;
            bytes = null;
        }
        if (bytes is null || bytes.Length < 32) return null;

        var completion = new TaskCompletionSource<BitmapImage?>();
        if (!dispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                completion.TrySetResult(await RemoteImageHelper.DecodeAsync(bytes));
            }
            catch
            {
                completion.TrySetResult(null);
            }
        }))
        {
            completion.TrySetResult(null);
        }
        return await completion.Task;
    }
}
