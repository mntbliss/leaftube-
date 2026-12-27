using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace leaftube.Core.Catalog;

public static class RemoteImageHelper
{
    private static readonly HttpClient HttpClient = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Referrer = new Uri("https://music.youtube.com/");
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

    public static async Task<BitmapImage?> DecodeAsync(byte[] bytes)
    {
        var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
        }
        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    public static async Task<BitmapImage?> LoadAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        try
        {
            var bytes = await LoadBytesAsync(imageUrl);
            if (bytes is null) return new BitmapImage(new Uri(imageUrl));
            return await DecodeAsync(bytes);
        }
        catch
        {
            try
            {
                return new BitmapImage(new Uri(imageUrl));
            }
            catch
            {
                return null;
            }
        }
    }
}
