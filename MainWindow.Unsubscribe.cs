using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace leaftube;

// Lets go of every event the window subscribed, when it closes.
public sealed partial class MainWindow
{
    private readonly PointerEventHandler anythingPressedHandler;
    private readonly PointerEventHandler queueWheelHandler;
    private readonly SmoothScroll queueScroll;
    private readonly SmoothScroll settingsScroll;

    // Each list in the settings and the queue is made again on its own, so each has its own.
    private readonly EventCleanup railCleanup = new();
    private readonly List<QueueCube> queueCubes = [];
    private readonly EventCleanup pluginListCleanup = new();
    private readonly EventCleanup lookListsCleanup = new();
    private readonly EventCleanup acrylicListCleanup = new();
    private readonly EventCleanup handleListCleanup = new();

    private void UnsubscribeAll()
    {
        UnsubscribeTimers();
        UnsubscribeWindow();
        nativePageRenderer.Close(NativePageContent);
        foreach (var cleanup in new[] { railCleanup, pluginListCleanup, lookListsCleanup, acrylicListCleanup, handleListCleanup, artistCleanup })
            cleanup.Run();
        foreach (var cube in queueCubes) cube.Close();
        pageScroll.Dispose();
        queueScroll.Dispose();
        settingsScroll.Dispose();
        themePicker.Dispose();
        trackReorderController.ReorderRequested -= OnTrackReorderRequested;
        trackReorderController.Dispose();
        UnsubscribeWebView();
    }

    private void UnsubscribeTimers()
    {
        positionTimer.Tick -= OnPositionTick;
        motionTimer.Tick -= OnMotionTick;
        resyncTimer.Tick -= OnResyncTick;
        if (keepAliveTimer is not null) keepAliveTimer.Tick -= OnKeepAliveTick;
        if (webViewHideTimer is not null) webViewHideTimer.Tick -= OnWebViewHideTick;
        if (videoLayoutTimer is not null) videoLayoutTimer.Tick -= OnVideoLayoutTick;
    }

    private void UnsubscribeWindow()
    {
        AppWindow.Changed -= OnAppWindowChanged;
        AppWindow.Closing -= OnAppWindowClosing;
        Activated -= OnActivated;
        Closed -= OnClosed;
        RootGrid.RemoveHandler(UIElement.PointerPressedEvent, anythingPressedHandler);
        QueueScrollViewer.RemoveHandler(UIElement.PointerWheelChangedEvent, queueWheelHandler);
        QueueScrollViewer.ViewChanged -= OnQueueScrollViewerViewChanged;
        NativePageScrollViewer.ViewChanged -= OnPageViewChanged;
        NativePageContent.ContextRequested -= OnCardContextRequested;
        QueueHost.ContextRequested -= OnCardContextRequested;
        CardFlyout.OpenChanged -= OnCardOpenChanged;
        YoutubeWebView.Loaded -= OnWebViewLoaded;
        ContentHost.SizeChanged -= OnVideoAreaSizeChanged;
        VideoFrame.SizeChanged -= OnVideoAreaSizeChanged;
        PlayerStage.SizeChanged -= OnVideoAreaSizeChanged;
        PlayerPageHost.SizeChanged -= OnVideoAreaSizeChanged;
        ProgressWaveCanvas.SizeChanged -= OnWaveCanvasSizeChanged;
        VolumeWaveCanvas.SizeChanged -= OnWaveCanvasSizeChanged;
    }

    private void UnsubscribeWebView()
    {
        try
        {
            if (YoutubeWebView.CoreWebView2 is not { } core) return;
            core.NavigationStarting -= OnNavigationStarting;
            core.NavigationCompleted -= OnNavigationCompleted;
            core.WebMessageReceived -= OnWebMessageReceived;
            core.ScriptDialogOpening -= OnScriptDialogOpening;
            core.NewWindowRequested -= OnNewWindowRequested;
            webViewSessionService.Release(core);
        }
        catch (Exception exception)
        {
            // Its browser can be gone already.
            ErrorLog.Write("close player", exception);
        }
    }
}
