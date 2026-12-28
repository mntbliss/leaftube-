using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace leaftube.UI.Helpers;

internal sealed class CoverArtController
{
    // A little longer than the old cover needs to drop out.
    private const int DropOutMs = 400;

    private string lastUrl = "";
    private bool showingFront = true;

    public async Task SetAsync(Border front, Border back, string? thumbnailUrl, DispatcherQueueSafe dispatcher)
    {
        var nextUrl = thumbnailUrl ?? "";
        if (string.Equals(lastUrl, nextUrl, StringComparison.OrdinalIgnoreCase) && (front.Background is ImageBrush || back.Background is ImageBrush)) return;

        var size = ImageCache.SizeFor(front.ActualHeight > 0 ? front.ActualHeight : double.NaN);
        var bitmap = await ImageCache.GetExactAsync(ImageFallbackHelper.LowResUrl(nextUrl), dispatcher.Queue, size)
            ?? await ImageCache.GetAsync(nextUrl, dispatcher.Queue, size);
        if (bitmap is null) return;
        if (string.Equals(lastUrl, nextUrl, StringComparison.OrdinalIgnoreCase) && (showingFront ? front : back).Background is ImageBrush)
            return;

        var incoming = showingFront ? back : front;
        var outgoing = showingFront ? front : back;
        incoming.Background = new ImageBrush { ImageSource = bitmap, Stretch = Stretch.UniformToFill };
        MotionHelper.Reset(incoming);
        MotionHelper.CoverDropIn(incoming);
        if (outgoing.Background is ImageBrush)
            MotionHelper.CoverDropOut(outgoing);
        showingFront = !showingFront;
        lastUrl = nextUrl;
        _ = FreeOldCoverAsync(front, back, outgoing);

        foreach (var highUrl in ImageFallbackHelper.HighResUrls(nextUrl))
        {
            var highBitmap = await ImageCache.GetExactAsync(highUrl, dispatcher.Queue, size);
            if (highBitmap is null) continue;
            incoming.Background = new ImageBrush { ImageSource = highBitmap, Stretch = Stretch.UniformToFill };
            break;
        }
    }

    // The cover of the last song is invisible, but would stay in memory.
    private async Task FreeOldCoverAsync(Border front, Border back, Border old)
    {
        var url = lastUrl;
        await Task.Delay(DropOutMs);
        // Another song can use it already.
        if (url == lastUrl && ReferenceEquals(old, showingFront ? back : front)) old.Background = null;
    }

    public void ApplyDefault(Border front, Border back, string coverPath)
    {
        if (!File.Exists(coverPath)) return;
        var brush = new ImageBrush
        {
            ImageSource = new BitmapImage(new Uri(coverPath)),
            Stretch = Stretch.UniformToFill,
        };
        front.Background = brush;
        back.Background = brush;
        lastUrl = "";
        showingFront = true;
    }

    internal readonly record struct DispatcherQueueSafe(Microsoft.UI.Dispatching.DispatcherQueue Queue);
}
