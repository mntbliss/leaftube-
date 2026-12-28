using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Media;

using Point = Windows.Foundation.Point;

namespace leaftube.UI.Helpers;

// Draws an icon from Assets/icons/svg as a Windows icon, for places that are not part of the app's own window.
// Curves are drawn as straight lines, so use it for icons with straight edges.
internal static class NativeIcon
{
    private const double ViewBoxSize = 512;
    private const int SamplesPerSide = 4;
    private const int BytesPerPixel = 4;

    // The caller frees it with Destroy.
    public static IntPtr Create(string iconName, int size, bool isWhite)
    {
        var edges = ReadEdges(iconName);
        var pixels = new byte[size * size * BytesPerPixel];
        var channel = isWhite ? byte.MaxValue : byte.MinValue;
        for (var index = 0; index < size * size; index++)
        {
            pixels.AsSpan(index * BytesPerPixel, 3).Fill(channel);
            pixels[index * BytesPerPixel + 3] = ReadCoverage(edges, index % size, index / size, ViewBoxSize / size);
        }

        var color = CreateBitmap(size, size, 1, BytesPerPixel * 8, pixels);
        var mask = CreateBitmap(size, size, 1, 1, new byte[(size + 15) / 16 * 2 * size]);
        var info = new IconInfo { IsIcon = true, Mask = mask, Color = color };
        var icon = CreateIconIndirect(ref info);
        DeleteObject(color);
        DeleteObject(mask);
        return icon;
    }

    public static void Destroy(IntPtr icon)
    {
        if (icon != IntPtr.Zero) DestroyIcon(icon);
    }

    private static List<(Point From, Point To)> ReadEdges(string iconName)
    {
        var edges = new List<(Point, Point)>();
        foreach (var figure in LeafIconGeometry.Get(iconName).CreateGeometry().Figures)
        {
            var from = figure.StartPoint;
            foreach (var segment in figure.Segments)
            {
                var to = segment switch
                {
                    LineSegment line => line.Point,
                    BezierSegment curve => curve.Point3,
                    QuadraticBezierSegment curve => curve.Point2,
                    ArcSegment arc => arc.Point,
                    _ => from,
                };
                edges.Add((from, to));
                from = to;
            }
            edges.Add((from, figure.StartPoint));
        }
        return edges;
    }

    // How much of a pixel is inside the shape, from 0 to 255. This is what makes the edges smooth.
    private static byte ReadCoverage(List<(Point From, Point To)> edges, int column, int row, double pixelSize)
    {
        var inside = 0;
        for (var sample = 0; sample < SamplesPerSide * SamplesPerSide; sample++)
        {
            var x = (column + (sample % SamplesPerSide + 0.5) / SamplesPerSide) * pixelSize;
            var y = (row + (sample / SamplesPerSide + 0.5) / SamplesPerSide) * pixelSize;
            if (IsInside(edges, x, y)) inside++;
        }
        return (byte)(inside * byte.MaxValue / (SamplesPerSide * SamplesPerSide));
    }

    private static bool IsInside(List<(Point From, Point To)> edges, double x, double y)
    {
        var isInside = false;
        foreach (var (from, to) in edges)
            if (from.Y > y != to.Y > y && x < (to.X - from.X) * (y - from.Y) / (to.Y - from.Y) + from.X)
                isInside = !isInside;
        return isInside;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
