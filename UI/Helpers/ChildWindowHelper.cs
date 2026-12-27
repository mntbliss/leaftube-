using System.Runtime.InteropServices;
using System.Text;

namespace leaftube.UI.Helpers;

internal static class ChildWindowHelper
{
    public static void SetWebViewWindowsVisible(IntPtr parentHwnd, bool isVisible)
    {
        Walk(parentHwnd, isVisible);
    }

    public static void SetWebViewCornerRadius(IntPtr parentHwnd, int radiusPx)
    {
        WalkCorners(parentHwnd, Math.Max(0, radiusPx));
    }

    public static void HideOffscreenWebViews(IntPtr parentHwnd)
    {
        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            var className = GetClassNameText(childHwnd);
            if (IsWebViewClass(className) && GetWindowRect(childHwnd, out var rect) && rect.Left < -200)
            {
                var cloak = 1;
                DwmSetWindowAttribute(childHwnd, 13, ref cloak, sizeof(int));
                ShowWindow(childHwnd, WindowInterop.SwHide);
            }
            return true;
        }, IntPtr.Zero);
    }

    private static void Walk(IntPtr parentHwnd, bool isVisible)
    {
        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            if (GetParent(childHwnd) != parentHwnd) return true;
            var className = GetClassNameText(childHwnd);
            if (IsWebViewClass(className))
            {
                var cloak = isVisible ? 0 : 1;
                DwmSetWindowAttribute(childHwnd, 13, ref cloak, sizeof(int));
                ShowWindow(childHwnd, isVisible ? WindowInterop.SwShow : WindowInterop.SwHide);
            }
            Walk(childHwnd, isVisible);
            return true;
        }, IntPtr.Zero);
    }

    private static void WalkCorners(IntPtr parentHwnd, int radiusPx)
    {
        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            var className = GetClassNameText(childHwnd);
            if (IsWebViewClass(className) && GetClientRect(childHwnd, out var rect))
            {
                var width = Math.Max(1, rect.Right - rect.Left);
                var height = Math.Max(1, rect.Bottom - rect.Top);
                if (width >= 32 && height >= 32)
                {
                    var diameter = Math.Max(2, radiusPx * 2);
                    var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, diameter, diameter);
                    if (region != IntPtr.Zero)
                        SetWindowRgn(childHwnd, region, true);
                    var preference = 2;
                    DwmSetWindowAttribute(childHwnd, 33, ref preference, sizeof(int));
                }
            }
            return true;
        }, IntPtr.Zero);
    }

    private static bool IsWebViewClass(string className)
    {
        return className.Contains("Chrome", StringComparison.OrdinalIgnoreCase)
            || className.Contains("WebView", StringComparison.OrdinalIgnoreCase)
            || className.Contains("Intermediate D3D", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetClassNameText(IntPtr hwnd)
    {
        var builder = new StringBuilder(256);
        _ = GetClassName(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
