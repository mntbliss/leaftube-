using Microsoft.UI.Xaml.Data;

namespace leaftube.UI.Helpers;

// What the small box above the handle of a slider says.
internal sealed partial class SliderText(Func<double, string> describe) : IValueConverter
{
    public static readonly SliderText Percent = new(DescribePercent);
    public static readonly SliderText PercentOfOne = new(DescribePartOfOne);
    public static readonly SliderText Seconds = new(DescribeSeconds);
    public static readonly SliderText Minutes = new(DescribeMinutes);
    // At zero, every hover motion keeps its own time.
    public static readonly SliderText HoverTime = new(DescribeHoverTime);

    public string Describe(double value) => describe(value);

    public object Convert(object value, Type targetType, object parameter, string language) => value is double number ? describe(number) : "";

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();

    private static string DescribePercent(double value) => Math.Round(value) + "%";

    private static string DescribePartOfOne(double value) => Math.Round(value * 100) + "%";

    private static string DescribeSeconds(double value) => Math.Round(value) + "s";

    private static string DescribeHoverTime(double value) => value > 0 ? FormattableString.Invariant($"{value:0.##}s") : "own";

    private static string DescribeMinutes(double value)
    {
        var minutes = (int)Math.Round(value);
        if (minutes == DeveloperSettings.MaxKeepMinutes) return "1 day";
        var hours = minutes / 60 is var full and > 0 ? full + (full == 1 ? " hour" : " hours") : "";
        return minutes % 60 is var rest and > 0 ? (hours + " " + rest + " minutes").TrimStart() : hours;
    }
}
