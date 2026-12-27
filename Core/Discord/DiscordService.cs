using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using leaftube.Models;

namespace leaftube.Core.Discord;

public sealed class DiscordService : IDisposable
{
    private const int HandshakeOpcode = 0;
    private const int MessageOpcode = 1;
    private const int CloseOpcode = 2;
    private const int PingOpcode = 3;
    private const int PongOpcode = 4;
    private const int PipeCount = 10;
    private const int PipeConnectTimeoutMs = 100;
    private const int MaxMessageBytes = 1_000_000;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(5);

    // Discord refuses the whole update when an optional field is null, so empty fields are left out.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly DiscordRichPresenceSettings options;
    private readonly SemaphoreSlim updateLock = new(1, 1);
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private NamedPipeClientStream? pipe;
    private volatile TaskCompletionSource<bool>? pendingReply;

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
    }

    public async Task ConnectAsync()
    {
        await updateLock.WaitAsync();
        try
        {
            await EnsureConnectedAsync();
        }
        finally
        {
            updateLock.Release();
        }
    }

    // Returns false when Discord did not take the update, so the caller can try again later.
    public async Task<bool> UpdatePresenceAsync(NowPlaying? nowPlaying)
    {
        if (!IsEnabled) return true;
        await updateLock.WaitAsync();
        try
        {
            if (!await EnsureConnectedAsync()) return false;
            var activity = DiscordActivityHelper.BuildDiscordActivity(nowPlaying, options);
            return await SendAsync(MessageOpcode, new
            {
                cmd = "SET_ACTIVITY",
                nonce = Guid.NewGuid().ToString(),
                args = new { pid = Environment.ProcessId, activity = activity is null ? null : BuildPayload(activity) },
            });
        }
        finally
        {
            updateLock.Release();
        }
    }

    private static object BuildPayload(DiscordActivity activity) => new
    {
        details = activity.Details,
        state = activity.State,
        timestamps = BuildTimestamps(activity),
        assets = new { large_image = activity.LargeImageKey, large_text = activity.LargeImageText },
        buttons = activity.Buttons?.Select(button => new { label = button.Label, url = button.Url }).ToList(),
    };

    private static Dictionary<string, long>? BuildTimestamps(DiscordActivity activity)
    {
        if (activity.IsPaused || activity.StartTimestamp <= 0) return null;
        var timestamps = new Dictionary<string, long> { ["start"] = activity.StartTimestamp };
        if (activity.EndTimestamp > activity.StartTimestamp)
            timestamps["end"] = activity.EndTimestamp;
        return timestamps;
    }

    private async Task<bool> EnsureConnectedAsync()
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(options.ApplicationId)) return false;
        if (pipe is { IsConnected: true }) return true;

        Disconnect();
        var connected = await OpenPipeAsync();
        if (connected is null) return false;
        pipe = connected;
        _ = ReadLoopAsync(connected);
        if (await SendAsync(HandshakeOpcode, new { v = 1, client_id = options.ApplicationId })) return true;
        Disconnect();
        return false;
    }

    private static async Task<NamedPipeClientStream?> OpenPipeAsync()
    {
        for (var pipeIndex = 0; pipeIndex < PipeCount; pipeIndex++)
        {
            var candidate = new NamedPipeClientStream(".", $"discord-ipc-{pipeIndex}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await candidate.ConnectAsync(PipeConnectTimeoutMs);
                return candidate;
            }
            catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
            {
                // Discord is not on this pipe. Try the next one.
                candidate.Dispose();
            }
        }
        return null;
    }

    private async Task<bool> SendAsync(int opcode, object message)
    {
        var target = pipe;
        if (target is null) return false;
        var reply = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        pendingReply = reply;
        try
        {
            await WriteFrameAsync(target, opcode, JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions));
            return await reply.Task.WaitAsync(ReplyTimeout);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException or TimeoutException)
        {
            if (IsEnabled) ErrorLog.Write("discord send", exception);
            Disconnect();
            return false;
        }
        finally
        {
            pendingReply = null;
        }
    }

    private async Task ReadLoopAsync(NamedPipeClientStream source)
    {
        var header = new byte[8];
        try
        {
            while (true)
            {
                await source.ReadExactlyAsync(header);
                var opcode = BitConverter.ToInt32(header, 0);
                var length = BitConverter.ToInt32(header, 4);
                if (length is < 0 or > MaxMessageBytes) break;
                var body = new byte[length];
                await source.ReadExactlyAsync(body);

                if (opcode == PingOpcode)
                {
                    await WriteFrameAsync(source, PongOpcode, body);
                    continue;
                }
                if (opcode == CloseOpcode)
                {
                    ErrorLog.Write("discord closed: " + Encoding.UTF8.GetString(body), null);
                    break;
                }
                pendingReply?.TrySetResult(IsAccepted(body));
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException or OperationCanceledException)
        {
            // Discord was closed or the presence was turned off. The next update connects again.
        }
        source.Dispose();
        if (ReferenceEquals(pipe, source)) pendingReply?.TrySetResult(false);
    }

    private static bool IsAccepted(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("evt", out var eventName) || eventName.ValueKind != JsonValueKind.String) return true;
            if (eventName.GetString() != "ERROR") return true;
        }
        catch (JsonException)
        {
        }
        ErrorLog.Write("discord refused: " + Encoding.UTF8.GetString(body), null);
        return false;
    }

    private async Task WriteFrameAsync(NamedPipeClientStream target, int opcode, byte[] body)
    {
        var frame = new byte[8 + body.Length];
        BitConverter.GetBytes(opcode).CopyTo(frame, 0);
        BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
        body.CopyTo(frame, 8);
        await writeLock.WaitAsync();
        try
        {
            await target.WriteAsync(frame);
        }
        finally
        {
            writeLock.Release();
        }
    }

    private void Disconnect()
    {
        var closing = pipe;
        pipe = null;
        closing?.Dispose();
        pendingReply?.TrySetResult(false);
    }

    public void Dispose()
    {
        IsEnabled = false;
        Disconnect();
    }
}
