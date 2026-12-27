using leaftube.Models;
using leaftube.Services;

namespace leaftube.Plugins;

public sealed class DiscordPlugin : ILeafPlugin
{
    private readonly DiscordService discordService;

    public DiscordPlugin(DiscordRichPresenceSettings settings)
    {
        discordService = new DiscordService(settings);
        IsEnabled = settings.IsEnabledByDefault;
    }

    public string Id => "discord";
    public string Name => "discord";
    public bool IsEnabled { get; private set; }
    public DiscordService Service => discordService;

    public void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
        discordService.SetEnabled(isEnabled);
    }

    public async Task StartAsync()
    {
        if (IsEnabled) await discordService.ConnectAsync();
    }

    public Task StopAsync()
    {
        discordService.Dispose();
        return Task.CompletedTask;
    }

    public Task OnNativeEventAsync(string eventName, string payloadJson) => Task.CompletedTask;
}
