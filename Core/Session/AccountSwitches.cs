namespace leaftube.Core.Session;

// Likes, saved songs and the like. A click shows at once, and YouTube is told meanwhile. When it does not accept it, the switch goes back.
internal sealed class AccountSwitches
{
    private readonly Dictionary<string, Run> runs = [];

    // Returns why it was not accepted, or null. The key says what is switched, like "like" and the id of a song.
    // A click while an earlier one is still sent does not send at the same time. Only the newest state is sent after it.
    public async Task<string?> SetAsync(string key, bool isOn, Action<bool> show, Func<bool, Task<string?>> sendAsync)
    {
        show(isOn);
        if (runs.TryGetValue(key, out var earlier))
        {
            earlier.IsWanted = isOn;
            // The first click says when something went wrong.
            await earlier.Done.Task;
            return null;
        }
        var run = runs[key] = new Run { IsWanted = isOn };
        var isAccepted = !isOn;
        try
        {
            while (run.IsWanted != isAccepted)
            {
                var isSent = run.IsWanted;
                if (await sendAsync(isSent) is { } refusal) return refusal;
                isAccepted = isSent;
            }
            return null;
        }
        finally
        {
            runs.Remove(key);
            if (run.IsWanted != isAccepted) show(isAccepted);
            run.Done.SetResult();
        }
    }

    private sealed class Run
    {
        public bool IsWanted { get; set; }
        public TaskCompletionSource Done { get; } = new();
    }
}
