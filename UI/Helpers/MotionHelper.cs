using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;

namespace leaftube.UI.Helpers;

internal static class MotionHelper
{
    // Does not keep the elements alive. A normal list here would hold every page ever shown.
    private static readonly ConditionalWeakTable<UIElement, StrongBox<int>> motionGenerations = [];

    private const int LeaveMs = 280;

    public static void Prepare(UIElement element)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Opacity = 1;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        visual.Scale = Vector3.One;
        visual.CenterPoint = CenterOf(element);
    }

    public static async Task SlidePageOutAsync(UIElement element)
    {
        MoveOut(element, new Vector3(-36, 0, 0));
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var scale = visual.Compositor.CreateVector3KeyFrameAnimation();
        scale.InsertKeyFrame(1f, new Vector3(0.96f, 0.96f, 1f));
        scale.Duration = TimeSpan.FromMilliseconds(LeaveMs);
        visual.StartAnimation("Scale", scale);
        await Task.Delay(LeaveMs);
    }

    public static void SlidePageIn(UIElement element) =>
        SpringIn(element, new Vector3(42, 0, 0), fromScale: 0.97f, moveDamping: 0.82f, movePeriodMs: 46, scalePeriodMs: 48, fadeMs: 260);

    // A list that is replaced by another one. Without scaling, because a long list would move a lot.
    public static Task ListOutAsync(UIElement element)
    {
        MoveOut(element, new Vector3(-36, 0, 0));
        return Task.Delay(LeaveMs);
    }

    public static void ListIn(UIElement element) =>
        SpringIn(element, new Vector3(42, 0, 0), fromScale: 1, moveDamping: 0.82f, movePeriodMs: 46, scalePeriodMs: 48, fadeMs: 260);

    // A menu or a question that opens.
    public static void CardIn(UIElement element)
    {
        SpringIn(element, new Vector3(0, 10, 0), fromScale: 0.94f, moveDamping: 0.82f, movePeriodMs: 40, scalePeriodMs: 40, fadeMs: 150);
        // Plays by itself when the card closes.
        var fade = ElementCompositionPreview.GetElementVisual(element).Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f);
        fade.Duration = TimeSpan.FromMilliseconds(120);
        fade.Target = "Opacity";
        ElementCompositionPreview.SetImplicitHideAnimation(element, fade);
    }

    private static void MoveOut(UIElement element, Vector3 to)
    {
        Prepare(element);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var move = visual.Compositor.CreateVector3KeyFrameAnimation();
        move.InsertKeyFrame(1f, to);
        move.Duration = TimeSpan.FromMilliseconds(LeaveMs);

        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f);
        fade.Duration = TimeSpan.FromMilliseconds(240);

        visual.StartAnimation("Translation", move);
        visual.StartAnimation("Opacity", fade);
    }

    private static void SpringIn(UIElement element, Vector3 from, float fromScale, float moveDamping, int movePeriodMs, int scalePeriodMs, int fadeMs)
    {
        Prepare(element);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Opacity = 0;
        visual.Properties.InsertVector3("Translation", from);
        visual.Scale = new Vector3(fromScale, fromScale, 1f);

        var move = visual.Compositor.CreateSpringVector3Animation();
        move.FinalValue = Vector3.Zero;
        move.DampingRatio = moveDamping;
        move.Period = TimeSpan.FromMilliseconds(movePeriodMs);

        var scale = visual.Compositor.CreateSpringVector3Animation();
        scale.FinalValue = Vector3.One;
        scale.DampingRatio = 0.8f;
        scale.Period = TimeSpan.FromMilliseconds(scalePeriodMs);

        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 1f);
        fade.Duration = TimeSpan.FromMilliseconds(fadeMs);

        visual.StartAnimation("Translation", move);
        visual.StartAnimation("Scale", scale);
        visual.StartAnimation("Opacity", fade);
    }

    public static void DropIn(UIElement element, int delayMs)
    {
        if (element is FrameworkElement frameworkElement && !frameworkElement.IsLoaded)
        {
            PrepareDropInStart(element);
            void OnLoaded(object sender, RoutedEventArgs e)
            {
                frameworkElement.Loaded -= OnLoaded;
                StartDropIn(element, delayMs);
            }
            frameworkElement.Loaded += OnLoaded;
            return;
        }

        StartDropIn(element, delayMs);
    }

    public static void OpenPlaylistStack(Grid stack, bool entered)
    {
        if (stack.Children.Count < 3) return;
        var profile = HoverMotionRegistry.Current;
        var spread = Math.Max(0.6f, (float)profile.Lift / 10f);
        AnimateStackLayer(stack.Children[0], entered ? new Vector3(8 * spread, 8 * spread, 0) : Vector3.Zero);
        AnimateStackLayer(stack.Children[1], entered ? new Vector3(4 * spread, 4 * spread, 0) : Vector3.Zero);
        AnimateStackLayer(stack.Children[2], entered ? new Vector3(-8 * spread, -10 * spread, 0) : Vector3.Zero);
    }

    // For everything that moves when hovered, when it is made. Doing it at the first hover makes the element flash.
    public static void PrepareHover(UIElement element) => ElementCompositionPreview.SetIsTranslationEnabled(element, true);

    public static void LiftOnHover(UIElement element, EventCleanup cleanup)
    {
        PrepareHover(element);
        cleanup.Hover(element, OnHoverEntered, OnHoverExited);
    }

    private static void OnHoverEntered(object sender, PointerRoutedEventArgs e) => HoverLift((UIElement)sender, true);

    private static void OnHoverExited(object sender, PointerRoutedEventArgs e) => HoverLift((UIElement)sender, false);

    public static void HoverLift(UIElement element, bool entered) => HoverLift(element, entered, HoverMotionRegistry.Current);

    public static void HoverLift(UIElement element, bool entered, HoverMotionProfile profile)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Opacity");
        visual.Opacity = 1;
        var center = CenterOf(element);
        var isBottomPivot = string.Equals(profile.Pivot, "bottom", StringComparison.OrdinalIgnoreCase);
        visual.CenterPoint = isBottomPivot ? new Vector3(center.X, center.Y * 2, 0) : center;
        visual.RotationAxis = new Vector3(0, 0, 1);

        var liftTarget = entered ? new Vector3(0, (float)-profile.Lift, 0) : Vector3.Zero;
        var scaleTarget = entered ? new Vector3((float)profile.Scale, (float)profile.Scale, 1f) : Vector3.One;
        var rotationTarget = entered ? (float)profile.Rotation : 0f;
        var generation = NextGeneration(element);
        var move = CreateHoverMove(visual.Compositor, profile, liftTarget);
        var scale = CreateHoverScale(visual.Compositor, profile, scaleTarget);
        var rotation = CreateHoverRotation(visual.Compositor, profile, rotationTarget);
        if (entered) InsertHoverSteps(visual.Compositor, profile, center.Y * 2, move, scale, rotation);
        visual.StartAnimation("Translation", move);
        visual.StartAnimation("Scale", scale);
        visual.StartAnimation("RotationAngleInDegrees", rotation);
        _ = CommitHoverAsync(element, generation, liftTarget, scaleTarget, rotationTarget, HoverMotionRegistry.DurationOf(profile) + 20);
    }

    public static void PrepareHoverCaption(UIElement title, UIElement fade)
    {
        PrepareCaptionLayer(title);
        PrepareCaptionLayer(fade);
    }

    public static void SlideHoverCaption(UIElement title, UIElement fade, bool entered)
    {
        SlideCaptionLayer(fade, entered);
        SlideCaptionLayer(title, entered);
    }

    public const int FadeMs = 180;
    public const int ResizeMs = 240;
    // Long enough for a change to be on the screen.
    public const int FrameMs = 40;

    public static void Fade(UIElement element, double opacity)
    {
        element.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(FadeMs) };
        element.Opacity = opacity;
    }

    // At once, also when it is fading.
    public static void SetOpacity(UIElement element, double opacity)
    {
        element.OpacityTransition = null;
        element.Opacity = opacity;
    }

    // From now on the element fades every time it is shown or hidden.
    public static void FadeOnVisibility(UIElement element)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(element).Compositor;
        ElementCompositionPreview.SetImplicitShowAnimation(element, CreateFade(0f, 1f));
        ElementCompositionPreview.SetImplicitHideAnimation(element, CreateFade(1f, 0f));

        ScalarKeyFrameAnimation CreateFade(float from, float to)
        {
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, from);
            fade.InsertKeyFrame(1f, to);
            fade.Duration = TimeSpan.FromMilliseconds(FadeMs);
            fade.Target = "Opacity";
            return fade;
        }
    }

    // The element has its new size already, and grows or shrinks into it from the old one.
    public static void ResizeFrom(FrameworkElement element, double width, double height)
    {
        var story = new Storyboard();
        Add("Width", width, element.Width);
        Add("Height", height, element.Height);
        story.Begin();

        void Add(string property, double from, double to)
        {
            var animation = new DoubleAnimation
            {
                From = from,
                To = to,
                // A little shorter than the wait for it.
                Duration = TimeSpan.FromMilliseconds(ResizeMs - 40),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                EnableDependentAnimation = true,
                FillBehavior = FillBehavior.Stop,
            };
            Storyboard.SetTarget(animation, element);
            Storyboard.SetTargetProperty(animation, property);
            story.Children.Add(animation);
        }
    }

    public static void CoverDropOut(UIElement element) => MoveOut(element, new Vector3(0, 28, 0));

    public static void CoverDropIn(UIElement element) =>
        SpringIn(element, new Vector3(0, -32, 0), fromScale: 0.96f, moveDamping: 0.76f, movePeriodMs: 44, scalePeriodMs: 46, fadeMs: 220);

    public static async Task RevealCircleAsync(UIElement element, bool expand, int durationMs = 460, Action? onHalfway = null)
    {
        if (element is not FrameworkElement frameworkElement) return;
        var width = (float)Math.Max(1, frameworkElement.ActualWidth);
        var height = (float)Math.Max(1, frameworkElement.ActualHeight);
        var center = new Vector2(width / 2f, height / 2f);
        var maxRadius = MathF.Sqrt((width * width) + (height * height)) / 2f + 24f;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var ellipse = compositor.CreateEllipseGeometry();
        ellipse.Center = center;
        var startRadius = expand ? Vector2.Zero : new Vector2(maxRadius, maxRadius);
        ellipse.Radius = startRadius;
        visual.Clip = compositor.CreateGeometricClip(ellipse);

        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var radius = compositor.CreateVector2KeyFrameAnimation();
        radius.InsertKeyFrame(0f, startRadius);
        radius.InsertKeyFrame(1f, expand ? new Vector2(maxRadius, maxRadius) : Vector2.Zero, easing);
        radius.Duration = TimeSpan.FromMilliseconds(durationMs);
        ellipse.StartAnimation("Radius", radius);
        if (onHalfway is not null)
        {
            var halfwayMs = Math.Max(1, durationMs / 2);
            await Task.Delay(halfwayMs);
            onHalfway();
            await Task.Delay(Math.Max(0, durationMs - halfwayMs));
        }
        else
        {
            await Task.Delay(durationMs);
        }
        if (expand)
            visual.Clip = null;
    }

    // Shows only a rounded rectangle of the element, this far inside its edges.
    public static void ClipRounded(UIElement element, double width, double height, double inset, double radius)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var corner = new Vector2((float)radius);
        visual.Clip = visual.Compositor.CreateRectangleClip((float)inset, (float)inset, (float)(width - inset), (float)(height - inset), corner, corner, corner, corner);
    }

    public static void ClearClip(UIElement element) => ElementCompositionPreview.GetElementVisual(element).Clip = null;

    public static void SearchPunch(UIElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        visual.StopAnimation("Scale");
        visual.CenterPoint = CenterOf(element);
        var punch = new Vector3(1.045f, 1.08f, 1f);
        visual.Scale = punch;

        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.9f), new Vector2(0.2f, 1f));
        var scale = compositor.CreateVector3KeyFrameAnimation();
        scale.InsertKeyFrame(0f, punch);
        scale.InsertKeyFrame(1f, Vector3.One, easing);
        scale.Duration = TimeSpan.FromMilliseconds(170);
        visual.StartAnimation("Scale", scale);
    }

    public static void SlideToggleThumb(UIElement thumb, bool toVideo, float travel, bool animate)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(thumb, true);
        var visual = ElementCompositionPreview.GetElementVisual(thumb);
        var target = new Vector3(toVideo ? travel : 0f, 0, 0);
        if (!animate)
        {
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", target);
            return;
        }

        var slide = visual.Compositor.CreateSpringVector3Animation();
        slide.FinalValue = target;
        slide.DampingRatio = 0.88f;
        slide.Period = TimeSpan.FromMilliseconds(140);
        visual.StartAnimation("Translation", slide);
    }

    public static void Reset(UIElement element)
    {
        Prepare(element);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        visual.StopAnimation("Scale");
        visual.StopAnimation("Opacity");
        visual.Opacity = 1;
        visual.Scale = Vector3.One;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        if (element is FrameworkElement frameworkElement)
            frameworkElement.Opacity = 1;
    }

    private static void PrepareDropInStart(UIElement element)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Opacity = 0;
        visual.Properties.InsertVector3("Translation", new Vector3(0, -18, 0));
        visual.Scale = new Vector3(0.96f, 0.96f, 1f);
    }

    private static void StartDropIn(UIElement element, int delayMs)
    {
        PrepareDropInStart(element);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        visual.CenterPoint = CenterOf(element);

        var delay = TimeSpan.FromMilliseconds(Math.Max(0, delayMs));

        var slide = compositor.CreateSpringVector3Animation();
        slide.FinalValue = Vector3.Zero;
        slide.DampingRatio = 0.78f;
        slide.Period = TimeSpan.FromMilliseconds(42);
        slide.DelayTime = delay;

        var scale = compositor.CreateSpringVector3Animation();
        scale.FinalValue = Vector3.One;
        scale.DampingRatio = 0.8f;
        scale.Period = TimeSpan.FromMilliseconds(44);
        scale.DelayTime = delay;

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f);
        fade.Duration = TimeSpan.FromMilliseconds(240);
        fade.DelayTime = delay;

        var generation = NextGeneration(element);
        visual.StartAnimation("Translation", slide);
        visual.StartAnimation("Scale", scale);
        visual.StartAnimation("Opacity", fade);
        _ = CommitDropInRestAsync(element, generation, delayMs);
    }

    private static void AnimateStackLayer(UIElement layer, Vector3 target)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(layer, true);
        var visual = ElementCompositionPreview.GetElementVisual(layer);
        visual.CenterPoint = CenterOf(layer);
        var generation = NextGeneration(layer);
        var profile = HoverMotionRegistry.Current;
        visual.StartAnimation("Translation", CreateHoverMove(visual.Compositor, profile, target));
        _ = CommitTranslationAsync(layer, generation, target, HoverMotionRegistry.DurationOf(profile) + 20);
    }

    private static void PrepareCaptionLayer(UIElement element)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Opacity = 0;
        visual.Properties.InsertVector3("Translation", new Vector3(0, 16, 0));
        if (element is FrameworkElement frameworkElement)
            frameworkElement.Opacity = 1;
    }

    private static void SlideCaptionLayer(UIElement element, bool entered)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var target = entered ? Vector3.Zero : new Vector3(0, 16, 0);
        var opacityTarget = entered ? 1f : 0f;
        var generation = NextGeneration(element);
        visual.StartAnimation("Translation", CreateSmoothMove(compositor, target, 450));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, opacityTarget, compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(450);
        visual.StartAnimation("Opacity", fade);
        _ = CommitCaptionAsync(element, generation, target, opacityTarget, 470);
    }

    private static Vector3KeyFrameAnimation CreateSmoothMove(Compositor compositor, Vector3 target, int durationMs)
    {
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var move = compositor.CreateVector3KeyFrameAnimation();
        move.InsertKeyFrame(1f, target, easing);
        move.Duration = TimeSpan.FromMilliseconds(durationMs);
        return move;
    }

    private static Vector3KeyFrameAnimation CreateHoverMove(Compositor compositor, HoverMotionProfile profile, Vector3 target)
    {
        var easing = CreateHoverEasing(compositor, profile.Easing);
        var move = compositor.CreateVector3KeyFrameAnimation();
        move.InsertKeyFrame(1f, target, easing);
        move.Duration = TimeSpan.FromMilliseconds(HoverMotionRegistry.DurationOf(profile));
        return move;
    }

    private static Vector3KeyFrameAnimation CreateHoverScale(Compositor compositor, HoverMotionProfile profile, Vector3 target)
    {
        var easing = CreateHoverEasing(compositor, profile.Easing);
        var scale = compositor.CreateVector3KeyFrameAnimation();
        scale.InsertKeyFrame(1f, target, easing);
        scale.Duration = TimeSpan.FromMilliseconds(HoverMotionRegistry.DurationOf(profile));
        return scale;
    }

    private static ScalarKeyFrameAnimation CreateHoverRotation(Compositor compositor, HoverMotionProfile profile, float target)
    {
        var easing = CreateHoverEasing(compositor, profile.Easing);
        var rotation = compositor.CreateScalarKeyFrameAnimation();
        rotation.InsertKeyFrame(1f, target, easing);
        rotation.Duration = TimeSpan.FromMilliseconds(HoverMotionRegistry.DurationOf(profile));
        return rotation;
    }

    private static void InsertHoverSteps(Compositor compositor, HoverMotionProfile profile, float elementHeight, Vector3KeyFrameAnimation move, Vector3KeyFrameAnimation scale, ScalarKeyFrameAnimation rotation)
    {
        // Distances are made for a card. A small button moves less.
        const float cardHeight = 120f;
        var size = Math.Min(1f, elementHeight / cardHeight);
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.33f, 0f), new Vector2(0.3f, 1f));
        foreach (var step in profile.Steps)
        {
            var at = (float)step.At;
            move.InsertKeyFrame(at, new Vector3((float)step.X, (float)step.Y, 0) * size, easing);
            scale.InsertKeyFrame(at, new Vector3((float)step.ScaleX, (float)step.ScaleY, 1f), easing);
            rotation.InsertKeyFrame(at, (float)step.Rotation, easing);
        }
    }

    private static CompositionEasingFunction CreateHoverEasing(Compositor compositor, string? easingName)
    {
        var easingKey = string.IsNullOrWhiteSpace(easingName) ? "smooth" : easingName.Trim().ToLowerInvariant();
        return easingKey switch
        {
            "spring" => compositor.CreateCubicBezierEasingFunction(new Vector2(0.18f, 0.9f), new Vector2(0.22f, 1.12f)),
            "arc" => compositor.CreateCubicBezierEasingFunction(new Vector2(0.22f, 1f), new Vector2(0.36f, 1f)),
            _ => compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)),
        };
    }

    private static async Task CommitHoverAsync(UIElement element, int generation, Vector3 translation, Vector3 scale, float rotation, int waitMs)
    {
        await Task.Delay(waitMs);
        if (CurrentGeneration(element) != generation) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        visual.StopAnimation("Scale");
        visual.StopAnimation("RotationAngleInDegrees");
        visual.Properties.InsertVector3("Translation", translation);
        visual.Scale = scale;
        visual.RotationAngleInDegrees = rotation;
    }

    private static async Task CommitTranslationAsync(UIElement element, int generation, Vector3 target, int waitMs)
    {
        await Task.Delay(waitMs);
        if (CurrentGeneration(element) != generation) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        visual.Properties.InsertVector3("Translation", target);
    }

    private static async Task CommitCaptionAsync(UIElement element, int generation, Vector3 target, float opacity, int waitMs)
    {
        await Task.Delay(waitMs);
        if (CurrentGeneration(element) != generation) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        visual.StopAnimation("Opacity");
        visual.Properties.InsertVector3("Translation", target);
        visual.Opacity = opacity;
    }

    private static async Task CommitDropInRestAsync(UIElement element, int generation, int delayMs)
    {
        await Task.Delay(Math.Max(0, delayMs) + 420);
        if (CurrentGeneration(element) != generation) return;
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        visual.StopAnimation("Scale");
        visual.StopAnimation("Opacity");
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        visual.Scale = Vector3.One;
        visual.Opacity = 1;
    }

    private static int NextGeneration(UIElement element) => ++motionGenerations.GetOrCreateValue(element).Value;

    private static int CurrentGeneration(UIElement element) =>
        motionGenerations.TryGetValue(element, out var generation) ? generation.Value : 0;

    private static Vector3 CenterOf(UIElement element)
    {
        if (element is FrameworkElement frameworkElement)
            return new Vector3((float)Math.Max(1, frameworkElement.ActualWidth) / 2f, (float)Math.Max(1, frameworkElement.ActualHeight) / 2f, 0);
        return new Vector3(0.5f, 0.5f, 0);
    }
}
