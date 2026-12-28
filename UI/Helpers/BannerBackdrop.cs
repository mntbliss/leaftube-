using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// A channel banner, or the user's own picture, behind the top of a page. It fades out itself instead of being covered with a color,
// so it also works when the window is see-through.
internal static class BannerBackdrop
{
    private const int LoadWidth = 1920;
    private const double DefaultAspect = 2.4;
    // A picture that is not a banner, like a square one, is cut to this instead of filling the whole page.
    private const double MinAspect = 2;
    private const int AppearMs = 350;

    // The banner is fully visible down to here, then fades out. Both are parts of its height.
    private const float FadeStart = 0.72f;
    private const float FadeMiddle = 0.87f;
    private const byte FadeMiddleAlpha = 130;

    // Goes behind the page's first child. The banner is as wide as the page and does not take any space.
    public static UIElement Create(StackPanel page, string bannerUrl, double opacity, IReadOnlyList<BannerLabel> labels)
    {
        var pagePadding = page.Padding;
        var layer = new Canvas { IsHitTestVisible = false, Margin = new Thickness(-pagePadding.Left, -pagePadding.Top, -pagePadding.Right, 0) };
        if (!Uri.TryCreate(bannerUrl, UriKind.Absolute, out var uri)) return layer;

        var compositor = ElementCompositionPreview.GetElementVisual(layer).Compositor;
        var image = StartLoad(uri);
        var fade = compositor.CreateLinearGradientBrush();
        fade.StartPoint = Vector2.Zero;
        fade.EndPoint = Vector2.UnitY;
        fade.ColorStops.Add(compositor.CreateColorGradientStop(FadeStart, Microsoft.UI.Colors.White));
        fade.ColorStops.Add(compositor.CreateColorGradientStop(FadeMiddle, Windows.UI.Color.FromArgb(FadeMiddleAlpha, 255, 255, 255)));
        fade.ColorStops.Add(compositor.CreateColorGradientStop(1, Windows.UI.Color.FromArgb(0, 255, 255, 255)));

        var picture = compositor.CreateSurfaceBrush(image);
        picture.Stretch = CompositionStretch.UniformToFill;
        var masked = compositor.CreateMaskBrush();
        masked.Source = picture;
        masked.Mask = fade;
        var visual = compositor.CreateSpriteVisual();
        visual.Brush = masked;
        visual.Opacity = 0;
        ElementCompositionPreview.SetElementChildVisual(layer, visual);

        var aspect = DefaultAspect;
        var isShown = false;
        void Place()
        {
            var width = layer.ActualWidth;
            if (width <= 0) return;
            visual.Size = new Vector2((float)width, (float)(width / aspect));
            // After the layout is done, because the labels below move too.
            layer.DispatcherQueue.TryEnqueue(UpdateLabels);
        }

        void UpdateLabels()
        {
            if (!layer.IsLoaded) return;
            foreach (var label in labels)
                if (label.Element.IsLoaded)
                    label.SetOnBanner(isShown && label.Element.TransformToVisual(layer).TransformPoint(default).Y < visual.Size.Y * FadeMiddle);
        }

        void OnPageSizeChanged(object sender, SizeChangedEventArgs args) => Place();

        layer.SizeChanged += (_, _) => Place();
        page.SizeChanged += OnPageSizeChanged;
        image.LoadCompleted += (_, result) =>
        {
            if (result.Status != LoadedImageSourceLoadStatus.Success) return;
            if (image.DecodedSize is { Width: > 0, Height: > 0 } size) aspect = Math.Max(MinAspect, size.Width / size.Height);
            isShown = true;
            Place();
            var appear = compositor.CreateScalarKeyFrameAnimation();
            appear.InsertKeyFrame(1, (float)opacity);
            appear.Duration = TimeSpan.FromMilliseconds(AppearMs);
            visual.StartAnimation("Opacity", appear);
        };
        layer.Unloaded += (_, _) =>
        {
            page.SizeChanged -= OnPageSizeChanged;
            image.Dispose();
        };
        return layer;
    }

    private static LoadedImageSurface StartLoad(Uri uri)
    {
        var maxSize = new Windows.Foundation.Size(LoadWidth, LoadWidth);
        // Windows keeps pictures by their address, so a changed file would still show the old picture.
        return uri.IsFile
            ? LoadedImageSurface.StartLoadFromStream(new MemoryStream(File.ReadAllBytes(uri.LocalPath)).AsRandomAccessStream(), maxSize)
            : LoadedImageSurface.StartLoadFromUri(uri, maxSize);
    }
}
