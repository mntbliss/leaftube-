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

    // WinUI places the page 1px below the top of the window, which shows as a line above the title bar.
    // This moves every placement of the page back to the very top.
    public static void RemoveTopGap(Window window)
    {
        var page = FindWindowEx(WindowInterop.GetHwnd(window), IntPtr.Zero, PageWindowClass, null);
        if (page == IntPtr.Zero || !SetWindowSubclass(page, PagePlacementHandler, 1, IntPtr.Zero)) return;
        SetWindowPos(page, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    private static IntPtr OnPageMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (message == WmWindowPosChanging)
        {
            var placement = Marshal.PtrToStructure<WindowPlacement>(lParam);
            var isPlaced = (placement.Flags & (SwpNoMove | SwpNoSize)) == 0;
            if (isPlaced && placement.Y > 0)
            {
                placement.Height += placement.Y;
                placement.Y = 0;
                Marshal.StructureToPtr(placement, lParam, false);
            }
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    // Colors the thin border that Windows draws around the window.
    public static void SetFrameColor(Window window, Windows.UI.Color color, bool isDark)
    {
        var hwnd = WindowInterop.GetHwnd(window);
        var useDarkMode = isDark ? 1 : 0;
        var frameColor = color.R | (color.G << 8) | (color.B << 16);
        _ = DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref useDarkMode, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, DwmBorderColor, ref frameColor, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref frameColor, sizeof(int));
        // Repaints the frame now. Otherwise the old color stays until the window is resized.
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    private const string PageWindowClass = "Microsoft.UI.Content.DesktopChildSiteBridge";
    private const uint WmWindowPosChanging = 0x0046;

    // Kept in a field, because Windows calls it for as long as the window lives.
    private static readonly SubclassProc PagePlacementHandler = OnPageMessage;

    private delegate IntPtr SubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public IntPtr Hwnd;
        public IntPtr InsertAfter;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public uint Flags;
    }

    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmBorderColor = 34;
    private const int DwmCaptionColor = 35;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string? title);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hwnd, SubclassProc handler, IntPtr id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
