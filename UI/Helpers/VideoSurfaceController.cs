using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.UI.Helpers;

internal sealed class VideoSurfaceController
{
    public int VideoWidth { get; private set; }
    public int VideoHeight { get; private set; }

    public async Task RefreshSizeAsync(WebView2 webView)
    {
        var size = await WebViewJson.ExecuteAsync<VideoSize>(webView, """
            (() => {
              const video = document.querySelector('#movie_player video.html5-main-video, #movie_player video, video.html5-main-video, video');
              return {
                width: video && video.videoWidth ? video.videoWidth : 0,
                height: video && video.videoHeight ? video.videoHeight : 0
              };
            })()
            """);
        if (size is { Width: > 0, Height: > 0 })
        {
            VideoWidth = size.Width;
            VideoHeight = size.Height;
        }
    }

    public void LayoutFrame(Grid stage, Border videoFrame, double fallbackWidth = 0, double fallbackHeight = 0)
    {
        var stageWidth = stage.ActualWidth >= 32 ? stage.ActualWidth : fallbackWidth;
        var stageHeight = stage.ActualHeight >= 32 ? stage.ActualHeight : fallbackHeight;
        if (stageWidth < 32 || stageHeight < 32) return;
        var ratio = VideoHeight <= 0 ? 16d / 9d : (double)VideoWidth / VideoHeight;
        var width = stageWidth;
        var height = width / ratio;
        if (height > stageHeight)
        {
            height = stageHeight;
            width = height * ratio;
        }
        videoFrame.Width = Math.Max(32, width);
        videoFrame.Height = Math.Max(32, height);
        videoFrame.HorizontalAlignment = HorizontalAlignment.Center;
        videoFrame.VerticalAlignment = VerticalAlignment.Center;
    }

    private sealed class VideoSize
    {
        public int Width { get; set; }
        public int Height { get; set; }
    }
}
