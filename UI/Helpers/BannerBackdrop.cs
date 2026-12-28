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

    // The picture shown last. Pages are drawn again each time they are opened, and loading it every time would fill the memory.
    private static Picture? current;

    // Goes behind the page's first child. The banner is as wide as the page and does not take any space.
    public static UIElement Create(StackPanel page, string bannerUrl, double opacity, EventCleanup cleanup)
    {
        var pagePadding = page.Padding;
        var layer = new Canvas { IsHitTestVisible = false, Margin = new Thickness(-pagePadding.Left, -pagePadding.Top, -pagePadding.Right, 0) };
        if (!Uri.TryCreate(bannerUrl, UriKind.Absolute, out var uri)) return layer;

        var compositor = ElementCompositionPreview.GetElementVisual(layer).Compositor;
        var picture = Load(uri);
        var fade = compositor.CreateLinearGradientBrush();
        fade.StartPoint = Vector2.Zero;
        fade.EndPoint = Vector2.UnitY;
        fade.ColorStops.Add(compositor.CreateColorGradientStop(FadeStart, Microsoft.UI.Colors.White));
        fade.ColorStops.Add(compositor.CreateColorGradientStop(FadeMiddle, Windows.UI.Color.FromArgb(FadeMiddleAlpha, 255, 255, 255)));
        fade.ColorStops.Add(compositor.CreateColorGradientStop(1, Windows.UI.Color.FromArgb(0, 255, 255, 255)));

        var surface = compositor.CreateSurfaceBrush(picture.Surface);
        surface.Stretch = CompositionStretch.UniformToFill;
        var masked = compositor.CreateMaskBrush();
        masked.Source = surface;
        masked.Mask = fade;
        var visual = compositor.CreateSpriteVisual();
        visual.Brush = masked;
        visual.Opacity = 0;
        ElementCompositionPreview.SetElementChildVisual(layer, visual);

        var aspect = DefaultAspect;
        var isGone = false;
        void Place()
        {
            var width = layer.ActualWidth;
            if (width <= 0 || isGone) return;
            visual.Size = new Vector2((float)width, (float)(width / aspect));
        }

        layer.SizeChanged += OnSizeChanged;
        _ = AppearAsync();
        cleanup.Add(Release);
        return layer;

        void OnSizeChanged(object sender, SizeChangedEventArgs e) => Place();

        // Windows cannot see that the page is gone while these are in use.
        void Release()
        {
            isGone = true;
            layer.SizeChanged -= OnSizeChanged;
            ElementCompositionPreview.SetElementChildVisual(layer, null);
            visual.Dispose();
            masked.Dispose();
            surface.Dispose();
            fade.Dispose();
        }

        async Task AppearAsync()
        {
            if (await picture.Aspect is not { } loadedAspect || isGone) return;
            aspect = Math.Max(MinAspect, loadedAspect);
            Place();
            var appear = compositor.CreateScalarKeyFrameAnimation();
            appear.InsertKeyFrame(1, (float)opacity);
            appear.Duration = TimeSpan.FromMilliseconds(AppearMs);
            visual.StartAnimation("Opacity", appear);
        }
    }

    private static Picture Load(Uri uri)
    {
        // The user's own picture always has the same address, so its time tells whether it was changed.
        var key = uri.IsFile ? $"{uri} {File.GetLastWriteTimeUtc(uri.LocalPath).Ticks}" : uri.ToString();
        if (current?.Key == key) return current;
        current?.Dispose();
        current = null;
        return current = new Picture(key, StartLoad(uri));
    }

    private static LoadedImageSurface StartLoad(Uri uri)
    {
        var maxSize = new Windows.Foundation.Size(LoadWidth, LoadWidth);
        // Windows keeps pictures by their address, so a changed file would still show the old picture.
        return uri.IsFile
            ? LoadedImageSurface.StartLoadFromStream(new MemoryStream(File.ReadAllBytes(uri.LocalPath)).AsRandomAccessStream(), maxSize)
            : LoadedImageSurface.StartLoadFromUri(uri, maxSize);
    }

    private sealed class Picture : IDisposable
    {
        private readonly TaskCompletionSource<double?> aspect = new();

        public Picture(string key, LoadedImageSurface surface)
        {
            Key = key;
            Surface = surface;
            Surface.LoadCompleted += OnLoadCompleted;
        }

        public string Key { get; }
        public LoadedImageSurface Surface { get; }

        // Null when the picture could not be loaded, or another one took its place before that.
        public Task<double?> Aspect => aspect.Task;

        public void Dispose()
        {
            Surface.LoadCompleted -= OnLoadCompleted;
            Surface.Dispose();
            aspect.TrySetResult(null);
        }

        private void OnLoadCompleted(LoadedImageSurface sender, LoadedImageSourceLoadCompletedEventArgs result)
        {
            Surface.LoadCompleted -= OnLoadCompleted;
            var isLoaded = result.Status == LoadedImageSourceLoadStatus.Success && Surface.DecodedSize is { Width: > 0, Height: > 0 };
            // The next page tries again.
            if (!isLoaded && current == this) current = null;
            aspect.TrySetResult(isLoaded ? Surface.DecodedSize.Width / Surface.DecodedSize.Height : null);
        }
    }
}
