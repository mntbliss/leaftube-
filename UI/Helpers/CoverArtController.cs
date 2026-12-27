using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace leaftube.UI.Helpers;

internal sealed class CoverArtController
{
    private string lastUrl = "";
    private bool showingFront = true;

    public async Task SetAsync(Border front, Border back, string? thumbnailUrl, DispatcherQueueSafe dispatcher)
    {
        var nextUrl = thumbnailUrl ?? "";
        if (string.Equals(lastUrl, nextUrl, StringComparison.OrdinalIgnoreCase) && front.Background is ImageBrush or SolidColorBrush)
        {
            if (front.Background is ImageBrush || back.Background is ImageBrush) return;
        }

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

        foreach (var highUrl in ImageFallbackHelper.HighResUrls(nextUrl))
        {
            var highBitmap = await ImageCache.GetExactAsync(highUrl, dispatcher.Queue, size);
            if (highBitmap is null) continue;
            incoming.Background = new ImageBrush { ImageSource = highBitmap, Stretch = Stretch.UniformToFill };
            break;
        }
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
