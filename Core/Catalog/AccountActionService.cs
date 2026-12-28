using System.Text.Json;

namespace leaftube.Core.Catalog;

// Likes, saves and subscribes for the signed-in account. YouTube answers with an error when it does not accept one.
internal sealed class AccountActionService(InnerTubeClient client)
{
    public Task SetSongLikedAsync(string videoId, bool isLiked) => RateAsync(new { videoId }, isLiked);

    // Puts a song into the library's songs or takes it out. The key says which song and which of the two.
    public async Task SendSongSavingAsync(string token)
    {
        using var document = await client.PostAsync("feedback", new Dictionary<string, object?> { ["feedbackTokens"] = new[] { token } });
        // A refused key does not come back as an error.
        var isDone = document.RootElement.TryGetProperty("feedbackResponses", out var responses)
            && responses.EnumerateArray().Any(response => response.TryGetProperty("isProcessed", out var processed) && processed.ValueKind == JsonValueKind.True);
        if (!isDone) throw new HttpRequestException("feedback was not processed");
    }

    // For YouTube, saving a playlist or an album and liking it is the same.
    public Task SetPlaylistSavedAsync(string playlistId, bool isSaved) => RateAsync(new { playlistId }, isSaved);

    public async Task SetSubscribedAsync(string channelId, bool isSubscribed)
    {
        using var document = await client.PostAsync(isSubscribed ? "subscription/subscribe" : "subscription/unsubscribe", new Dictionary<string, object?>
        {
            ["channelIds"] = new[] { channelId },
        });
    }

    private async Task RateAsync(object target, bool isLiked)
    {
        using var document = await client.PostAsync(isLiked ? "like/like" : "like/removelike", new Dictionary<string, object?> { ["target"] = target });
    }
}
