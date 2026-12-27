namespace leaftube.UI.Helpers;

internal sealed class HoverMotionProfile
{
    public string Id { get; set; } = "parabola";
    public string Name { get; set; } = "parabola";
    public double Lift { get; set; }
    public double Scale { get; set; } = 1;
    public double Rotation { get; set; }
    public int DurationMs { get; set; } = 720;
    public string Easing { get; set; } = "parabola";
}
