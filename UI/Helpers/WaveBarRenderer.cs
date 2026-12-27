using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace leaftube.UI.Helpers;

internal sealed class WaveBarRenderer
{
    public double Phase { get; set; }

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

    private double WaveY(double x) => 11
        + Math.Sin((x / 16.0) + Phase) * 3.4
        + Math.Sin((x / 8.0) - Phase * 0.7) * 1.3;

    private PathGeometry BuildGeometry(double width)
    {
        var figure = new PathFigure { StartPoint = new Point(0, 11) };
        var segment = new PolyLineSegment();
        for (var x = 0d; x <= width; x += 5)
        {
            segment.Points.Add(new Point(x, WaveY(x)));
        }
        figure.Segments.Add(segment);
        return new PathGeometry { Figures = { figure } };
    }
}
