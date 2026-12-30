using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace leaftube.Core.Catalog;

public static class RemoteImageHelper
{
    private static readonly HttpClient HttpClient = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Referrer = new Uri(MusicUrl.Home);
        return client;
    }

    public static async Task<byte[]?> LoadBytesAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        try
        {
            var bytes = await HttpClient.GetByteArrayAsync(imageUrl);
            return bytes.Length < 32 ? null : bytes;
        }
        catch
        {
            return null;
        }
    }

    // The height is the size it is shown at. 0 keeps the size of the image.
    public static async Task<BitmapImage?> DecodeAsync(byte[] bytes, int height)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
        }
        stream.Seek(0);
        var bitmap = new BitmapImage { DecodePixelType = DecodePixelType.Logical };
        // Without this a small card would keep the whole picture in memory. Covers are never taller than wide.
        if (height > 0) bitmap.DecodePixelHeight = height;
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    // Windows unpacks a BitmapImage again when its card is redrawn, and the card is empty until that is done.
    // These pixels are always ready, so the card never flashes. They need more memory, so this is only for small covers.
    public static async Task<BitmapSource> DecodePixelsAsync(byte[] bytes, int height)
    {
        using var stream = new MemoryStream(bytes);
        var decoder = await BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
        var shrink = Math.Min(1, (double)height / decoder.PixelHeight);
        var transform = new BitmapTransform
        {
            ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * shrink)),
            ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * shrink)),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb);
        var bitmap = new WriteableBitmap((int)transform.ScaledWidth, (int)transform.ScaledHeight);
        using (var pixels = bitmap.PixelBuffer.AsStream()) pixels.Write(data.DetachPixelData());
        bitmap.Invalidate();
        return bitmap;
    }
}
