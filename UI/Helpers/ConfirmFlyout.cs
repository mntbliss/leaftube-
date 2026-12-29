using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace leaftube.UI.Helpers;

// Asks next to an element before something is deleted.
internal static class ConfirmFlyout
{
    // The action returns what went wrong, or null when it worked and the question can close.
    public static void Show(FrameworkElement target, string question, string note, string confirmText, string? fontFamily, Func<Task<string?>> action)
    {
        var noteText = new TextBlock { Text = note, FontSize = 12, Foreground = ThemeService.GetBrush("LeafMutedTextBrush"), TextWrapping = TextWrapping.Wrap };
        var keep = new Button { Content = "keep it", Style = (Style)Application.Current.Resources["LeafIconButtonStyle"], Width = 88 };
        var confirm = new Button
        {
            Content = confirmText,
            Style = (Style)Application.Current.Resources["LeafFilledButtonStyle"],
            Background = ThemeService.GetBrush("LeafDangerBrush"),
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
        };
        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = (Style)Application.Current.Resources["LeafFlyoutPresenterStyle"],
            Content = new StackPanel
            {
                Width = 240,
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = question, Foreground = ThemeService.GetBrush("LeafTextBrush"), TextWrapping = TextWrapping.Wrap },
                    noteText,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { keep, confirm } },
                },
            },
        };
        keep.Click += OnKeepClicked;
        confirm.Click += OnConfirmClicked;
        flyout.Closed += OnClosed;
        FontHelper.Apply(flyout.Content, fontFamily);
        flyout.ShowAt(target);

        void OnKeepClicked(object sender, RoutedEventArgs e) => flyout.Hide();

        async void OnConfirmClicked(object sender, RoutedEventArgs e)
        {
            confirm.IsEnabled = false;
            if (await action() is { } problem)
            {
                noteText.Text = problem;
                confirm.IsEnabled = true;
            }
            else flyout.Hide();
        }

        void OnClosed(object? sender, object e)
        {
            keep.Click -= OnKeepClicked;
            confirm.Click -= OnConfirmClicked;
            flyout.Closed -= OnClosed;
        }
    }
}
