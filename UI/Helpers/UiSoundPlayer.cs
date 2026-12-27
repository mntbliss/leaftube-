using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace leaftube.UI.Helpers;

internal static class UiSoundPlayer
{
    private static readonly List<MediaPlayer> ActivePlayers = [];
    private static InMemoryRandomAccessStream? keyStream;
    public static double Volume { get; set; } = 0.3;

    public static void PlayKey()
    {
        if (Volume <= 0.001) return;
        try
        {
            keyStream ??= CreateBrownKeyStream();
            keyStream.Seek(0);
            var player = new MediaPlayer
            {
                Volume = Math.Clamp(Volume, 0, 1),
                Source = MediaSource.CreateFromStream(keyStream.CloneStream(), "audio/wav"),
            };
            player.MediaEnded += (_, _) =>
            {
                player.Dispose();
                ActivePlayers.Remove(player);
            };
            ActivePlayers.Add(player);
            player.Play();
        }
        catch
        {
        }
    }

    private static InMemoryRandomAccessStream CreateBrownKeyStream()
    {
        const int sampleRate = 44100;
        const int sampleCount = 2646;
        var samples = new short[sampleCount];
        var random = new Random(17);
        for (var index = 0; index < sampleCount; index++)
        {
            var t = index / (double)sampleRate;
            var envelope = Math.Exp(-t * 62);
            var click = (random.NextDouble() * 2 - 1) * Math.Exp(-t * 140) * 0.28;
            var thock = Math.Sin(2 * Math.PI * 168 * t) * Math.Exp(-t * 48) * 0.62;
            var wood = Math.Sin(2 * Math.PI * 312 * t) * Math.Exp(-t * 70) * 0.22;
            var bump = t > 0.011 && t < 0.02 ? Math.Sin(2 * Math.PI * 240 * (t - 0.011)) * 0.18 : 0;
            var value = (click + thock + wood + bump) * envelope;
            samples[index] = (short)Math.Clamp(value * 24000, short.MinValue, short.MaxValue);
        }

        var dataSize = samples.Length * 2;
        var bytes = new byte[44 + dataSize];
        WriteAscii(bytes, 0, "RIFF");
        BitConverter.GetBytes(36 + dataSize).CopyTo(bytes, 4);
        WriteAscii(bytes, 8, "WAVE");
        WriteAscii(bytes, 12, "fmt ");
        BitConverter.GetBytes(16).CopyTo(bytes, 16);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 20);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 22);
        BitConverter.GetBytes(sampleRate).CopyTo(bytes, 24);
        BitConverter.GetBytes(sampleRate * 2).CopyTo(bytes, 28);
        BitConverter.GetBytes((short)2).CopyTo(bytes, 32);
        BitConverter.GetBytes((short)16).CopyTo(bytes, 34);
        WriteAscii(bytes, 36, "data");
        BitConverter.GetBytes(dataSize).CopyTo(bytes, 40);
        System.Buffer.BlockCopy(samples, 0, bytes, 44, dataSize);

        var stream = new InMemoryRandomAccessStream();
        var writer = new DataWriter(stream);
        writer.WriteBytes(bytes);
        writer.StoreAsync().AsTask().ConfigureAwait(false).GetAwaiter().GetResult();
        writer.DetachStream();
        stream.Seek(0);
        return stream;
    }

    private static void WriteAscii(byte[] buffer, int offset, string text)
    {
        for (var index = 0; index < text.Length; index++)
            buffer[offset + index] = (byte)text[index];
    }
}
