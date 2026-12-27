using System.Runtime.InteropServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace leaftube.Plugins;

// Makes the empty parts of a window see-through, so a round window has smooth edges.
internal sealed class TransparentBackdrop : SystemBackdrop
{
    private const uint WmEraseBackground = 0x0014;
    private const int ThreadTypeCurrent = 2;
    private const int BlurEnable = 0x1;
    private const int BlurRegion = 0x2;
    private const int BlackBrush = 4;

    private static Windows.UI.Composition.Compositor? compositor;
    private static IntPtr queueController;
    private readonly SubclassProc subclass;

    public TransparentBackdrop() => subclass = OnMessage;

    // Call once before the window is shown.
    public void Attach(IntPtr hwnd)
    {
        var region = CreateRectRgn(-2, -2, -1, -1);
        var blur = new BlurBehind { Flags = BlurEnable | BlurRegion, IsEnabled = true, Region = region };
        DwmEnableBlurBehindWindow(hwnd, ref blur);
        DeleteObject(region);
        SetWindowSubclass(hwnd, subclass, 1, IntPtr.Zero);
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        connectedTarget.SystemBackdrop = GetCompositor().CreateColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        disconnectedTarget.SystemBackdrop = null;
    }

    // Called when the theme switches between light and dark. The base version throws, because this backdrop has no colors to update.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
    }

    private static Windows.UI.Composition.Compositor GetCompositor()
    {
        if (compositor is not null) return compositor;
        if (Windows.System.DispatcherQueue.GetForCurrentThread() is null)
        {
            var options = new QueueOptions { Size = Marshal.SizeOf<QueueOptions>(), ThreadType = ThreadTypeCurrent };
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out queueController));
        }
        return compositor = new Windows.UI.Composition.Compositor();
    }

    private IntPtr OnMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr data)
    {
        if (message != WmEraseBackground || !GetClientRect(hwnd, out var rect))
            return DefSubclassProc(hwnd, message, wParam, lParam);
        FillRect(wParam, ref rect, GetStockObject(BlackBrush));
        return 1;
    }

    private delegate IntPtr SubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind
    {
        public int Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool IsEnabled;
        public IntPtr Region;
        [MarshalAs(UnmanagedType.Bool)] public bool HasMaximizedTransition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueueOptions
    {
        public int Size;
        public int ThreadType;
        public int ApartmentType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);

    [DllImport("dwmapi.dll")]
    private static extern int DwmEnableBlurBehindWindow(IntPtr hwnd, ref BlurBehind blur);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr hdc, ref Rect rect, IntPtr brush);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hwnd, SubclassProc proc, UIntPtr id, IntPtr data);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
