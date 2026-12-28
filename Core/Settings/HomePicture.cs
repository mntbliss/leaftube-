using Windows.Graphics.Imaging;

namespace leaftube.Core.Settings;

// The user's own picture for the home page. The app keeps a copy, so the original can be moved or deleted.
internal static class HomePicture
{
    public static readonly string[] FileTypes = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];

    private const double MaxWidth = 1920;

    public static string FilePath { get; } = AppFolder.PathOf("home-picture.png");

    public static bool Exists => File.Exists(FilePath);

    // Turns photos upright and makes big ones smaller. The old picture stays when the new one cannot be read.
    public static async Task SaveAsync(string sourcePath)
    {
        using var source = File.OpenRead(sourcePath);
        var decoder = await BitmapDecoder.CreateAsync(source.AsRandomAccessStream());
        var scale = Math.Min(1, MaxWidth / decoder.OrientedPixelWidth);
        var size = new BitmapTransform
        {
            ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale),
            ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        using var picture = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, size, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);

        using var result = new MemoryStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, result.AsRandomAccessStream());
        encoder.SetSoftwareBitmap(picture);
        await encoder.FlushAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllBytesAsync(FilePath, result.ToArray());
    }
}
