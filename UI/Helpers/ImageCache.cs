using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;

namespace leaftube.UI.Helpers;

// Keeps the covers used last. Older ones are dropped, and are freed once nothing on screen shows them.
internal static class ImageCache
{
    // For covers of any size. Small covers are kept in one of the sizes below.
    public const int FullSize = 0;

    private const int IconSize = 64;
    // The songs next to the player. These covers are kept as pixels, see RemoteImageHelper.DecodePixelsAsync.
    private const int QueueSize = 110;
    private const int CardSize = 180;
    private const long MaxBytes = 96L * 1024 * 1024;
    private const int BytesPerPixel = 4;
    private const int UnusedMinutes = 10;

    private static readonly Dictionary<string, LinkedListNode<Entry>> memory = new(StringComparer.OrdinalIgnoreCase);
    private static readonly LinkedList<Entry> newestFirst = [];
    private static readonly Dictionary<string, Task<BitmapSource?>> inflight = new(StringComparer.OrdinalIgnoreCase);
    private static long usedBytes;

    // The size to load for a cover shown this big. An unknown size (NaN) loads the whole image.
    public static int SizeFor(double shownSize) => shownSize switch
    {
        <= IconSize => IconSize,
        <= QueueSize => QueueSize,
        <= CardSize => CardSize,
        _ => FullSize,
    };

    // 1.5 when Windows shows everything at 150%.
    public static double ScreenScale => App.MainWindowInstance?.Content?.XamlRoot?.RasterizationScale ?? 1;

    public static Task<BitmapSource?> GetAsync(string? imageUrl, DispatcherQueue dispatcherQueue, int size) =>
        GetAsync(imageUrl, dispatcherQueue, size, allowFallbacks: true);

    public static Task<BitmapSource?> GetExactAsync(string? imageUrl, DispatcherQueue dispatcherQueue, int size) =>
        GetAsync(imageUrl, dispatcherQueue, size, allowFallbacks: false);

    private static async Task<BitmapSource?> GetAsync(string? imageUrl, DispatcherQueue dispatcherQueue, int size, bool allowFallbacks)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        var key = $"{size} {imageUrl}";
        if (memory.TryGetValue(key, out var cached))
        {
            newestFirst.Remove(cached);
            newestFirst.AddFirst(cached);
            cached.Value.LastUsed = DateTime.UtcNow;
            return cached.Value.Bitmap;
        }
        if (inflight.TryGetValue(key, out var pending)) return await pending;

        var loadTask = LoadCoreAsync(imageUrl, dispatcherQueue, size, allowFallbacks);
        inflight[key] = loadTask;
        try
        {
            var bitmap = await loadTask;
            if (bitmap is not null) Keep(key, bitmap);
            return bitmap;
        }
        finally
        {
            inflight.Remove(key);
        }
    }

    private static void Keep(string key, BitmapSource bitmap)
    {
        if (memory.ContainsKey(key)) return;
        var entry = new Entry(key, bitmap, (long)bitmap.PixelWidth * bitmap.PixelHeight * BytesPerPixel);
        memory[key] = newestFirst.AddFirst(entry);
        usedBytes += entry.Bytes;
        while (usedBytes > MaxBytes && newestFirst.Last is { } oldest && oldest.Value != entry) Drop(oldest);
    }

    // Covers that are still on screen stay there. They are only loaded again the next time.
    public static void DropUnused()
    {
        var oldestToKeep = DateTime.UtcNow.AddMinutes(-UnusedMinutes);
        while (newestFirst.Last is { } oldest && oldest.Value.LastUsed < oldestToKeep) Drop(oldest);
    }

    private static void Drop(LinkedListNode<Entry> node)
    {
        newestFirst.Remove(node);
        memory.Remove(node.Value.Key);
        usedBytes -= node.Value.Bytes;
    }

    private static async Task<BitmapSource?> LoadCoreAsync(string imageUrl, DispatcherQueue dispatcherQueue, int size, bool allowFallbacks)
    {
        byte[]? bytes = null;
        var candidates = allowFallbacks ? ImageFallbackHelper.BuildFallbacks(imageUrl) : [imageUrl];
        foreach (var candidate in candidates)
        {
            bytes = await RemoteImageHelper.LoadBytesAsync(candidate);
            if (bytes is not null) break;
        }
        if (bytes is null) return null;

        var completion = new TaskCompletionSource<BitmapSource?>();
        if (!dispatcherQueue.TryEnqueue(Decode)) completion.TrySetResult(null);
        return await completion.Task;

        async void Decode()
        {
            try
            {
                completion.TrySetResult(size == QueueSize
                    ? await RemoteImageHelper.DecodePixelsAsync(bytes, (int)Math.Ceiling(size * ScreenScale))
                    : await RemoteImageHelper.DecodeAsync(bytes, size));
            }
            catch
            {
                completion.TrySetResult(null);
            }
        }
    }

    private sealed class Entry(string key, BitmapSource bitmap, long bytes)
    {
        public string Key { get; } = key;
        public BitmapSource Bitmap { get; } = bitmap;
        public long Bytes { get; } = bytes;
        public DateTime LastUsed { get; set; } = DateTime.UtcNow;
    }
}
