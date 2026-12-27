using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace leaftube.UI.Helpers;

internal static class WindowChromeHelper
{
    public static void ApplyBorderlessRounded(Window window, UIElement titleBar)
    {
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(titleBar);
        var appWindow = WindowInterop.GetAppWindow(window);
        if (appWindow.Presenter is OverlappedPresenter presenter)
            presenter.SetBorderAndTitleBar(false, false);

        var hwnd = WindowInterop.GetHwnd(window);
        var cornerPreference = 2;
        _ = DwmSetWindowAttribute(hwnd, 33, ref cornerPreference, sizeof(int));
        var borderColor = unchecked((int)0xFFFFFFFE);
        _ = DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
