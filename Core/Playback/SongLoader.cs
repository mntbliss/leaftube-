using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.Core.Playback;

// Starts a song in the hidden player. Picking a newer song makes the older request stop.
internal sealed class SongLoader(WebView2 webView, YoutubePlayerService player)
{
    private const int StartAttempts = 24;
    private const int StartDelayMs = 120;
    private const int ReadyAttempts = 200;
    private const int ReadyDelayMs = 50;

    private int currentToken;

    public int BeginPlay() => ++currentToken;

    public bool IsPlayCurrent(int token) => token == currentToken;

    public async Task PlayAsync(string href, int token, double startSeconds = 0)
    {
        var videoId = YoutubeUrlHelper.ReadVideoId(href);
        if (videoId.Length == 0) return;
        await WaitUntilReadyAsync(token);
        if (!IsPlayCurrent(token)) return;

        var arguments = string.Join(", ",
            JsonSerializer.Serialize(videoId),
            JsonSerializer.Serialize(YoutubeUrlHelper.ReadPlaylistId(href)),
            JsonSerializer.Serialize(startSeconds));
        await webView.ExecuteScriptAsync($"typeof window.__leafPlayVideo === 'function' && window.__leafPlayVideo({arguments})");
        if (await HasStartedAsync(videoId, token) || !IsPlayCurrent(token)) return;

        // The player did not take the song directly, so open it the way a link on the page would.
        await player.OpenWatchLinkAsync(href);
        await HasStartedAsync(videoId, token);
    }

    // Right after launch the page is still loading, and a song that is asked for too early gets lost.
    private async Task WaitUntilReadyAsync(int token)
    {
        for (var attempt = 0; attempt < ReadyAttempts && IsPlayCurrent(token); attempt++)
        {
            if (await player.IsReadyAsync()) return;
            await Task.Delay(ReadyDelayMs);
        }
    }

    private async Task<bool> HasStartedAsync(string videoId, int token)
    {
        for (var attempt = 0; attempt < StartAttempts && IsPlayCurrent(token); attempt++)
        {
            if (await player.ReadCurrentVideoIdAsync() == videoId) return true;
            await Task.Delay(StartDelayMs);
        }
        return false;
    }
}
