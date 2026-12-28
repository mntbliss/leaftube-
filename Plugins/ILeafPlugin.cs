namespace leaftube.Plugins;

public interface ILeafPlugin
{
    string Id { get; }
    string Name { get; }
    bool IsEnabled { get; }
    Task StartAsync();
    Task StopAsync();
    void SetEnabled(bool isEnabled);
    Task OnNativeEventAsync(string eventName, string payloadJson);
}
