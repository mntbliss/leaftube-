using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using leaftube.Models;

namespace leaftube.UI.Services;

internal sealed class CatalogPageUiService
{
    private readonly NativePageRenderer renderer = new();

    public NativePageRenderer Renderer => renderer;

    public void ShowSkeleton(StackPanel host, Func<string, Brush> getBrush) =>
        renderer.RenderSkeleton(host, getBrush);

    public void ShowRetry(StackPanel host, Func<string, Brush> getBrush, Microsoft.UI.Xaml.RoutedEventHandler retry) =>
        renderer.RenderRetry(host, getBrush, retry);
}
