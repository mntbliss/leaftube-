using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Blurs what is behind the window, tinted with the background color of the theme.
internal sealed class AcrylicBackdrop : SystemBackdrop
{
    // 0 shows only the blur, 1 only the color. High enough to keep text readable over any wallpaper.
    private const float TintOpacity = 0.35f;
    private const float LuminosityOpacity = 0.6f;

    // Always active, so the blur stays when another window is in front.
    private readonly SystemBackdropConfiguration configuration = new() { IsInputActive = true };
    private readonly DesktopAcrylicController controller = CreateController();

    public static bool IsSupported => DesktopAcrylicController.IsSupported();

    public void SetTheme(Windows.UI.Color background, bool isDark, double? opacity)
    {
        configuration.Theme = isDark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light;
        controller.TintColor = background;
        controller.FallbackColor = background;
        controller.TintOpacity = (float?)opacity ?? TintOpacity;
        controller.LuminosityOpacity = (float?)opacity ?? LuminosityOpacity;
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        controller.SetSystemBackdropConfiguration(configuration);
        controller.AddSystemBackdropTarget(connectedTarget);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        controller.RemoveSystemBackdropTarget(disconnectedTarget);
    }

    // The base version throws once the window was hidden, and the colors are set in SetTheme anyway.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
    }

    private static DesktopAcrylicController CreateController()
    {
        DispatcherQueue.GetForCurrentThread().EnsureSystemDispatcherQueue();
        return new DesktopAcrylicController();
    }
}
