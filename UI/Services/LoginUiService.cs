namespace leaftube.UI.Services;

internal sealed class LoginUiService
{
    public bool IsOpen { get; private set; }

    public void MarkOpen() => IsOpen = true;
    public void MarkClosed() => IsOpen = false;
}
