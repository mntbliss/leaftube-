using System.Runtime.InteropServices;

namespace leaftube.UI.Helpers;

internal sealed class VideoCornerOverlay : IDisposable
{
    private IntPtr hwnd;
    private IntPtr parentHwnd;
    private int lastX = int.MinValue;
    private int lastY = int.MinValue;
    private int lastWidth;
    private int lastHeight;
    private int lastRadius;
    private int lastBorderWidth;
    private uint lastFill;
    private uint lastBorder;

    public void Show(IntPtr ownerHwnd, int x, int y, int width, int height, int radius, int borderWidth, Windows.UI.Color fill, Windows.UI.Color border)
    {
        if (width < 16 || height < 16 || ownerHwnd == IntPtr.Zero || IsIconic(ownerHwnd) || !IsWindowVisible(ownerHwnd))
        {
            Hide();
            return;
        }

        EnsureWindow(ownerHwnd);
        var fillKey = ToBgra(fill);
        var borderKey = ToBgra(border);
        if (x != lastX || y != lastY || width != lastWidth || height != lastHeight || radius != lastRadius || borderWidth != lastBorderWidth || fillKey != lastFill || borderKey != lastBorder)
        {
            Paint(width, height, radius, borderWidth, fill, border);
            SetWindowPos(hwnd, HwndTop, x, y, width, height, SwpNoActivate | SwpShowWindow);
            lastX = x;
            lastY = y;
            lastWidth = width;
            lastHeight = height;
            lastRadius = radius;
            lastBorderWidth = borderWidth;
            lastFill = fillKey;
            lastBorder = borderKey;
        }
        else
        {
            SetWindowPos(hwnd, HwndTop, 0, 0, 0, 0, SwpNoActivate | SwpShowWindow | SwpNoMove | SwpNoSize);
        }
    }

    public void Raise()
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return;
        SetWindowPos(hwnd, HwndTop, 0, 0, 0, 0, SwpNoActivate | SwpNoMove | SwpNoSize);
    }

    public void Hide()
    {
        if (hwnd != IntPtr.Zero)
            ShowWindow(hwnd, SwHide);
        lastX = int.MinValue;
    }

    public void Dispose()
    {
        if (hwnd == IntPtr.Zero) return;
        DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
        parentHwnd = IntPtr.Zero;
    }

    private void EnsureWindow(IntPtr ownerHwnd)
    {
        if (hwnd != IntPtr.Zero && parentHwnd == ownerHwnd) return;
        if (hwnd != IntPtr.Zero)
        {
            DestroyWindow(hwnd);
            hwnd = IntPtr.Zero;
        }

        parentHwnd = ownerHwnd;
        hwnd = CreateWindowEx(
            WsExLayered | WsExTransparent | WsExNoActivate,
            "Static",
            "",
            WsChild | WsClipSiblings,
            0, 0, 16, 16,
            ownerHwnd,
            IntPtr.Zero,
            GetModuleHandle(null),
            IntPtr.Zero);
    }

    private void Paint(int width, int height, int radius, int borderWidth, Windows.UI.Color fill, Windows.UI.Color border)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var info = new BitmapInfo
        {
            Header = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf<BitmapInfoHeader>(),
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32,
                Compression = 0,
            },
        };
        var bitmap = CreateDIBSection(memDc, ref info, 0, out var bits, IntPtr.Zero, 0);
        var old = SelectObject(memDc, bitmap);
        var pixels = new int[width * height];
        var fillPixel = Premultiply(fill);
        var borderPixel = Premultiply(border);
        var innerRadius = Math.Max(0, radius - borderWidth);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var insideOuter = InsideRoundedRect(x + 0.5, y + 0.5, 0, 0, width, height, radius);
                var insideInner = InsideRoundedRect(x + 0.5, y + 0.5, borderWidth, borderWidth, width - borderWidth, height - borderWidth, innerRadius);
                pixels[y * width + x] = !insideOuter ? fillPixel : !insideInner ? borderPixel : 0;
            }
        }
        Marshal.Copy(pixels, 0, bits, pixels.Length);
        var size = new Size { Cx = width, Cy = height };
        var pointSource = new Point();
        var blend = new BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
        UpdateLayeredWindow(hwnd, screenDc, IntPtr.Zero, ref size, memDc, ref pointSource, 0, ref blend, 2);
        SelectObject(memDc, old);
        DeleteObject(bitmap);
        DeleteDC(memDc);
        ReleaseDC(IntPtr.Zero, screenDc);
    }

    private static bool InsideRoundedRect(double x, double y, int left, int top, int right, int bottom, int radius)
    {
        if (x < left || y < top || x >= right || y >= bottom) return false;
        var r = Math.Max(0, radius);
        var inCornerX = x < left + r || x >= right - r;
        var inCornerY = y < top + r || y >= bottom - r;
        if (!inCornerX || !inCornerY) return true;
        var cx = x < left + r ? left + r : right - r;
        var cy = y < top + r ? top + r : bottom - r;
        var dx = x - cx;
        var dy = y - cy;
        return (dx * dx) + (dy * dy) <= r * r;
    }

    private static int Premultiply(Windows.UI.Color color)
    {
        var a = color.A;
        var r = color.R * a / 255;
        var g = color.G * a / 255;
        var b = color.B * a / 255;
        return (a << 24) | (r << 16) | (g << 8) | b;
    }

    private static uint ToBgra(Windows.UI.Color color) => (uint)((color.A << 24) | (color.R << 16) | (color.G << 8) | color.B);

    private const int WsChild = 0x40000000;
    private const int WsClipSiblings = 0x04000000;
    private const int WsExLayered = 0x80000;
    private const int WsExTransparent = 0x20;
    private const int WsExNoActivate = 0x08000000;
    private const int SwHide = 0;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private static readonly IntPtr HwndTop = IntPtr.Zero;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size { public int Cx; public int Cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public int Colors;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref Size psize, IntPtr hdcSrc, ref Point pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfo pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
}
