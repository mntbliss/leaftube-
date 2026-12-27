using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using leaftube.Helpers;
using leaftube.Models;

namespace leaftube.Services;

public sealed class DiscordService : IDisposable
{
    private readonly DiscordRichPresenceSettings options;
    private NamedPipeClientStream? pipe;
    private bool isReady;
    private readonly object gate = new();

    public bool IsEnabled { get; private set; }

    public DiscordService(DiscordRichPresenceSettings options)
    {
        this.options = options;
        IsEnabled = options.IsEnabledByDefault;
    }

    public void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
        if (!IsEnabled) Disconnect();
        else _ = ConnectAsync();
    }

    public async Task ConnectAsync()
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(options.ApplicationId)) return;
        if (pipe is { IsConnected: true } && isReady) return;

        try
        {
            Disconnect();
            for (var pipeIndex = 0; pipeIndex < 10; pipeIndex++)
            {
                try
                {
                    var candidate = new NamedPipeClientStream(".", $"discord-ipc-{pipeIndex}", PipeDirection.InOut, PipeOptions.Asynchronous);
                    await candidate.ConnectAsync(400);
                    pipe = candidate;
                    break;
                }
                catch
                {
                    // try next Discord IPC pipe
                }
            }
            if (pipe is null || !pipe.IsConnected) return;

            await WriteFrameAsync(0, JsonSerializer.Serialize(new { v = 1, client_id = options.ApplicationId }));
            _ = ReadLoopAsync();
            await Task.Delay(400);
            if (pipe is { IsConnected: true }) isReady = true;
        }
        catch
        {
            Disconnect();
        }
    }

    public async Task UpdatePresenceAsync(NowPlaying? nowPlaying)
    {
        if (!IsEnabled) return;
        if (pipe is not { IsConnected: true } || !isReady) await ConnectAsync();
        if (pipe is not { IsConnected: true } || !isReady) return;

        var activity = DiscordActivityHelper.BuildDiscordActivity(nowPlaying, options);
        Dictionary<string, object?>? activityPayload = null;
        if (activity is not null)
        {
            activityPayload = new Dictionary<string, object?>
            {
                ["details"] = activity.Details,
                ["state"] = activity.State,
                ["timestamps"] = BuildTimestamps(activity),
                ["assets"] = new Dictionary<string, object?>
                {
                    ["large_image"] = activity.LargeImageKey,
                    ["large_text"] = activity.LargeImageText,
                },
                ["buttons"] = activity.Buttons?.Select(button => new Dictionary<string, string>
                {
                    ["label"] = button.Label,
                    ["url"] = button.Url,
                }).ToList(),
            };
        }

        var payload = new Dictionary<string, object?>
        {
            ["cmd"] = "SET_ACTIVITY",
            ["nonce"] = Guid.NewGuid().ToString(),
            ["args"] = new Dictionary<string, object?>
            {
                ["pid"] = Environment.ProcessId,
                ["activity"] = activityPayload,
            },
        };

        try
        {
            await WriteFrameAsync(1, JsonSerializer.Serialize(payload));
        }
        catch
        {
            Disconnect();
        }
    }

    private static Dictionary<string, object?>? BuildTimestamps(DiscordActivity activity)
    {
        if (activity.IsPaused || activity.StartTimestamp <= 0) return null;
        var timestamps = new Dictionary<string, object?> { ["start"] = activity.StartTimestamp };
        if (activity.EndTimestamp > activity.StartTimestamp)
            timestamps["end"] = activity.EndTimestamp;
        return timestamps;
    }

    private async Task ReadLoopAsync()
    {
        var header = new byte[8];
        try
        {
            while (pipe is { IsConnected: true })
            {
                var readHeader = await ReadExactAsync(header);
                if (!readHeader) break;
                var length = BitConverter.ToInt32(header, 4);
                if (length <= 0 || length > 1_000_000) break;
                var body = new byte[length];
                if (!await ReadExactAsync(body)) break;
                var json = Encoding.UTF8.GetString(body);
                if (json.Contains("READY", StringComparison.OrdinalIgnoreCase) || json.Contains("\"evt\":\"READY\""))
                    isReady = true;
            }
        }
        catch
        {
            Disconnect();
        }
    }

    private async Task<bool> ReadExactAsync(byte[] buffer)
    {
        if (pipe is null) return false;
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await pipe.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset));
            if (read <= 0) return false;
            offset += read;
        }
        return true;
    }

    private async Task WriteFrameAsync(int opcode, string json)
    {
        if (pipe is null) return;
        var body = Encoding.UTF8.GetBytes(json);
        var header = new byte[8];
        BitConverter.GetBytes(opcode).CopyTo(header, 0);
        BitConverter.GetBytes(body.Length).CopyTo(header, 4);
        lock (gate)
        {
            pipe.Write(header, 0, header.Length);
            pipe.Write(body, 0, body.Length);
            pipe.Flush();
        }
        await Task.CompletedTask;
    }

    private void Disconnect()
    {
        isReady = false;
        try { pipe?.Dispose(); } catch { }
        pipe = null;
    }

    public void Dispose() => Disconnect();
}
