namespace leaftube.UI.Helpers;

internal sealed class HoverMotionProfile
{
    public string Id { get; set; } = "scale";
    public string Name { get; set; } = "scale";
    public double Lift { get; set; }
    public double Scale { get; set; } = 1;
    public double Rotation { get; set; }
    public int DurationMs { get; set; } = 720;
    public string Easing { get; set; } = "smooth";
    // The point that stays still while the card stretches: "center" or "bottom".
    public string Pivot { get; set; } = "center";
    // Poses played one after another on hover. Without them the card moves straight to Lift, Scale and Rotation.
    public List<HoverStep> Steps { get; set; } = [];
}

// At is the moment in the animation, from 0 to 1. X and Y are the distance moved in pixels.
internal sealed record HoverStep(double At, double X = 0, double Y = 0, double ScaleX = 1, double ScaleY = 1, double Rotation = 0);
