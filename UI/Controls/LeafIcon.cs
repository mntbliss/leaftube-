using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using PathShape = Microsoft.UI.Xaml.Shapes.Path;
using Point = Windows.Foundation.Point;
using Path = System.IO.Path;

namespace leaftube;

public sealed class LeafIcon : Grid
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(LeafIcon), new PropertyMetadata("leaf", OnIconChanged));

    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
        nameof(IconSize), typeof(double), typeof(LeafIcon), new PropertyMetadata(18d, OnIconChanged));

    public static readonly DependencyProperty BrushKeyProperty = DependencyProperty.Register(
        nameof(BrushKey), typeof(string), typeof(LeafIcon), new PropertyMetadata("LeafButtonBrush", OnIconChanged));

    // An icon with this name shows the slider handle picked in the settings.
    public const string HandleIcon = "handle";

    private readonly PathShape fillPath = CreatePath();

    public LeafIcon()
    {
        IsHitTestVisible = false;
        Children.Add(fillPath);
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
    }

    // Stays for as long as the icon, because it can be taken out and put back with other colors.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Rebuild();
        SizeChanged -= OnSizeChanged;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (fillPath.Data is null) Rebuild();
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public string BrushKey
    {
        get => (string)GetValue(BrushKeyProperty);
        set => SetValue(BrushKeyProperty, value);
    }

    public void Rebuild()
    {
        try
        {
            RebuildCore();
        }
        catch
        {
        }
    }

    public static void RebuildHandles(DependencyObject root)
    {
        if (root is LeafIcon { Icon: HandleIcon } icon) icon.Rebuild();
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            RebuildHandles(VisualTreeHelper.GetChild(root, index));
    }

    private void RebuildCore()
    {
        Width = IconSize;
        Height = IconSize;
        var spec = LeafIconGeometry.Get(Icon == HandleIcon ? SliderHandles.Current.Icon : Icon);
        fillPath.Data = spec.CreateGeometry();
        fillPath.Width = IconSize;
        fillPath.Height = IconSize;
        fillPath.Stretch = Stretch.Uniform;
        fillPath.Fill = ThemeService.GetBrush(BrushKey);
        fillPath.Stroke = null;
        fillPath.StrokeThickness = 0;
        fillPath.Opacity = 1;
        fillPath.RenderTransform = null;
    }

    private static PathShape CreatePath() => new()
    {
        Stretch = Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static void OnIconChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is LeafIcon icon && icon.IsLoaded)
            icon.Rebuild();
    }
}

internal sealed class LeafIconSpec
{
    public LeafIconSpec(IReadOnlyList<string> paths) => Paths = paths;

    public IReadOnlyList<string> Paths { get; }

    public PathGeometry CreateGeometry()
    {
        var geometry = new PathGeometry { FillRule = FillRule.EvenOdd };
        foreach (var path in Paths)
            LeafIconGeometry.ParseInto(geometry, path);
        return geometry;
    }
}

internal static class LeafIconGeometry
{
    public static LeafIconSpec Get(string? name)
    {
        var key = (name ?? "icon").ToLowerInvariant().Replace(".png", "").Replace(".svg", "");
        if (key is "leaf") key = "icon";
        var svg = ReadSvg(key) ?? ReadSvg("icon") ?? "";
        var paths = new List<string>();
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(svg, "d=\"([^\"]+)\""))
            paths.Add(match.Groups[1].Value);
        return new LeafIconSpec(paths);
    }

    public static void ParseInto(PathGeometry geometry, string data)
    {
        PathFigure? figure = null;
        Point current = default;
        Point start = default;
        Point cubicControl = default;
        Point quadControl = default;
        var tokens = Tokenize(data);
        var index = 0;
        var command = "M";
        while (index < tokens.Count)
        {
            if (tokens[index].Length == 1 && char.IsLetter(tokens[index][0]))
                command = tokens[index++];
            if (index >= tokens.Count && char.ToUpperInvariant(command[0]) != 'Z')
                break;
            var relative = char.IsLower(command[0]);
            var op = char.ToUpperInvariant(command[0]);
            switch (op)
            {
                case 'M':
                    if (figure is not null) geometry.Figures.Add(figure);
                    current = ReadPoint(tokens, ref index, current, relative);
                    start = current;
                    figure = new PathFigure { StartPoint = current, IsClosed = false };
                    command = relative ? "l" : "L";
                    break;
                case 'L':
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new LineSegment { Point = current });
                    break;
                case 'H':
                    current = new Point(relative ? current.X + ReadNumber(tokens, ref index) : ReadNumber(tokens, ref index), current.Y);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new LineSegment { Point = current });
                    break;
                case 'V':
                    current = new Point(current.X, relative ? current.Y + ReadNumber(tokens, ref index) : ReadNumber(tokens, ref index));
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new LineSegment { Point = current });
                    break;
                case 'C':
                    var c1 = ReadPoint(tokens, ref index, current, relative);
                    var c2 = ReadPoint(tokens, ref index, current, relative);
                    cubicControl = c2;
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new BezierSegment { Point1 = c1, Point2 = c2, Point3 = current });
                    break;
                case 'S':
                    var reflected = new Point(current.X * 2 - cubicControl.X, current.Y * 2 - cubicControl.Y);
                    var s2 = ReadPoint(tokens, ref index, current, relative);
                    cubicControl = s2;
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new BezierSegment { Point1 = reflected, Point2 = s2, Point3 = current });
                    break;
                case 'Q':
                    var q1 = ReadPoint(tokens, ref index, current, relative);
                    quadControl = q1;
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new QuadraticBezierSegment { Point1 = q1, Point2 = current });
                    break;
                case 'T':
                    var reflectedQuad = new Point(current.X * 2 - quadControl.X, current.Y * 2 - quadControl.Y);
                    quadControl = reflectedQuad;
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new QuadraticBezierSegment { Point1 = reflectedQuad, Point2 = current });
                    break;
                case 'A':
                    var rx = ReadNumber(tokens, ref index);
                    var ry = ReadNumber(tokens, ref index);
                    _ = ReadNumber(tokens, ref index);
                    var large = ReadFlag(tokens, ref index);
                    var sweep = ReadFlag(tokens, ref index);
                    current = ReadPoint(tokens, ref index, current, relative);
                    figure ??= new PathFigure { StartPoint = current, IsClosed = false };
                    figure.Segments.Add(new ArcSegment
                    {
                        Size = new Windows.Foundation.Size(Math.Abs(rx), Math.Abs(ry)),
                        IsLargeArc = large,
                        SweepDirection = sweep ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
                        Point = current,
                    });
                    break;
                case 'Z':
                    if (figure is not null)
                    {
                        figure.IsClosed = true;
                        geometry.Figures.Add(figure);
                        figure = null;
                    }
                    current = start;
                    break;
            }

            // A smooth curve mirrors the last control point only when it follows another curve of its kind.
            if (op is not ('C' or 'S')) cubicControl = current;
            if (op is not ('Q' or 'T')) quadControl = current;
        }
        if (figure is not null) geometry.Figures.Add(figure);
    }

    private static string? ReadSvg(string key)
    {
        foreach (var root in IconRoots())
        {
            var svgPath = Path.Combine(root, "Assets", "icons", "svg", key + ".svg");
            if (File.Exists(svgPath))
                return File.ReadAllText(svgPath);
        }
        return null;
    }

    private static IEnumerable<string> IconRoots()
    {
        yield return AppContext.BaseDirectory;
        var assemblyDirectory = Path.GetDirectoryName(typeof(LeafIcon).Assembly.Location);
        if (!string.IsNullOrWhiteSpace(assemblyDirectory))
            yield return assemblyDirectory;
        yield return Directory.GetCurrentDirectory();
    }

    private static List<string> Tokenize(string data)
    {
        var tokens = new List<string>();
        var current = "";
        foreach (var ch in data)
        {
            if (char.IsLetter(ch) && ch is not 'e' and not 'E')
            {
                if (current.Length > 0) tokens.Add(current);
                tokens.Add(ch.ToString());
                current = "";
            }
            else if (char.IsWhiteSpace(ch) || ch == ',')
            {
                if (current.Length > 0) tokens.Add(current);
                current = "";
            }
            else if ((ch == '-' || ch == '+') && current.Length > 0 && current[^1] is not 'e' and not 'E')
            {
                tokens.Add(current);
                current = ch.ToString();
            }
            else if (ch == '.' && current.Contains('.'))
            {
                tokens.Add(current);
                current = ".";
            }
            else
            {
                current += ch;
            }
        }
        if (current.Length > 0) tokens.Add(current);
        return tokens;
    }

    private static Point ReadPoint(List<string> tokens, ref int index, Point current, bool relative)
    {
        var point = new Point(ReadNumber(tokens, ref index), ReadNumber(tokens, ref index));
        return relative ? new Point(current.X + point.X, current.Y + point.Y) : point;
    }

    private static bool ReadFlag(List<string> tokens, ref int index)
    {
        var token = tokens[index];
        if (token.Length > 1 && (token[0] == '0' || token[0] == '1') && token.All(ch => ch is '0' or '1'))
        {
            tokens[index] = token[1..];
            return token[0] == '1';
        }
        return ReadNumber(tokens, ref index) > 0.5;
    }

    private static double ReadNumber(List<string> tokens, ref int index) =>
        double.Parse(tokens[index++], System.Globalization.CultureInfo.InvariantCulture);
}
