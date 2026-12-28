using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace leaftube.UI.Helpers;

internal sealed class WaveBarRenderer
{
    public double Speed { get; set; } = 1;
    public double Height { get; set; } = 1;
    public double Count { get; set; } = 1;
    private double phase;

    public void Move(double seconds) => phase -= 1.6 * Speed * seconds;

    public void Draw(Canvas canvas, ShapePath track, ShapePath fill, LeafIcon handle, double fraction)
    {
        var width = canvas.ActualWidth;
        if (width <= 0) return;
        var position = width * Math.Clamp(fraction, 0, 1);
        track.Data = BuildGeometry(width);
        fill.Data = BuildGeometry(width);
        fill.Clip = new RectangleGeometry
        {
            Rect = new Rect(0, 0, position, 22),
        };
        Canvas.SetLeft(handle, position - handle.IconSize / 2);
        Canvas.SetTop(handle, WaveY(position) - handle.IconSize / 2);
    }

    private double WaveY(double x)
    {
        var angle = x / 27 * Count;
        return 11 + (Math.Sin(angle + phase) * 3.4 + Math.Sin(angle * 2 - phase * 0.7) * 1.1) * Height;
    }

    private PathGeometry BuildGeometry(double width)
    {
        var figure = new PathFigure { StartPoint = new Point(0, WaveY(0)) };
        var segment = new PolyLineSegment();
        for (var x = 0d; x <= width; x += 5)
        {
            segment.Points.Add(new Point(x, WaveY(x)));
        }
        figure.Segments.Add(segment);
        return new PathGeometry { Figures = { figure } };
    }
}
