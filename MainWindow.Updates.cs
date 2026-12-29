using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube;

// The update card in the header: a wave while the new version downloads, then a button that installs it.
public sealed partial class MainWindow
{
    // From 0 to 100. Null when nothing is downloading.
    private int? updatePercent;

    public async Task DownloadUpdateAsync()
    {
        var version = await updateService.DownloadLatestAsync(ReportUpdatePercent);
        updatePercent = null;
        UpdateProgress.Visibility = Visibility.Collapsed;
        UpdateMotion();
        if (version is null) return;
        ToolTipService.SetToolTip(UpdateButton, $"restart to get leaftube {version}. it also installs the next time you open the app.");
        UpdateButton.Content = $"pwease update to v{version} (´;ω;`)";
        ShowUpdateTextColor();
        UpdateButton.Visibility = Visibility.Visible;
    }

    // The download runs on another thread.
    private void ReportUpdatePercent(int percent)
    {
        DispatcherQueue.TryEnqueue(Show);

        void Show()
        {
            // The last report can come after the download is done.
            if (UpdateButton.Visibility == Visibility.Visible) return;
            updatePercent = percent;
            UpdatePercentText.Text = percent + "%";
            UpdateProgress.Visibility = Visibility.Visible;
            UpdateMotion();
        }
    }

    private void DrawUpdateWave()
    {
        if (updatePercent is { } percent)
            waveBarRenderer.Draw(UpdateWaveCanvas, UpdateWaveTrack, UpdateWaveFill, UpdateHandle, percent / 100d);
    }

    private void ShowUpdateTextColor() =>
        UpdateButton.Foreground = ThemeService.MostReadable(GetThemeBrush("LeafAccentBrush"), GetThemeBrush("LeafTextBrush"), GetThemeBrush("LeafBackgroundBrush"));

    private void OnUpdateClicked(object sender, RoutedEventArgs e)
    {
        updateService.InstallAfterExit();
        QuitApp();
    }
}
