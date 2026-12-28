using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// What a page shows when it has nothing in it, or when it could not be loaded.
internal static class PageMessage
{
    private const double ReportWidth = 620;
    private const double ReportHeight = 240;

    public static FrameworkElement CreateEmpty(string text, Func<string, Brush> getBrush) => new TextBlock
    {
        Text = text,
        FontSize = 17,
        Foreground = getBrush("LeafMutedTextBrush"),
        HorizontalAlignment = HorizontalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 72, 0, 72),
    };

    // The report can be changed before it is copied or sent. Without a way to send it, that button is off.
    public static FrameworkElement CreateFailure(string text, string report, Func<string, Brush> getBrush, Action retry, Action<string> copy, Func<string, Task<bool>>? send)
    {
        var box = new TextBox
        {
            // Has to come before the text. Without it a text box keeps only the first line.
            AcceptsReturn = true,
            Text = report,
            IsSpellCheckEnabled = false,
            TextWrapping = TextWrapping.Wrap,
            Height = ReportHeight,
            FontSize = 12,
            Foreground = getBrush("LeafTextBrush"),
        };
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        var status = new TextBlock
        {
            Text = "this is what the developer gets. change or delete anything you want first.",
            FontSize = 12,
            Foreground = getBrush("LeafMutedTextBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };

        var copyButton = CreateButton("copy", getBrush);
        copyButton.Click += (_, _) =>
        {
            copy(box.Text);
            status.Text = "copied";
        };
        var sendButton = CreateButton(send is null ? "send (not set up)" : "send to developer", getBrush);
        sendButton.IsEnabled = send is not null;
        sendButton.Opacity = send is null ? 0.5 : 1;
        sendButton.Click += async (_, _) =>
        {
            if (send is null || string.IsNullOrWhiteSpace(box.Text)) return;
            sendButton.IsEnabled = false;
            status.Text = "sending...";
            var isSent = await send(box.Text);
            status.Text = isSent ? "sent, thank uu (´｡• ᵕ •｡`)" : "it did not go through. you can copy it instead.";
            // Off after it was sent, so the same report does not arrive twice.
            sendButton.IsEnabled = !isSent;
            sendButton.Opacity = isSent ? 0.5 : 1;
        };

        var details = new StackPanel
        {
            Spacing = 10,
            Visibility = Visibility.Collapsed,
            Children =
            {
                new Border { Child = box, Background = getBrush("LeafSurfaceBrush"), CornerRadius = new CornerRadius(14), Padding = new Thickness(6) },
                status,
                CreateRow(copyButton, sendButton),
            },
        };

        var retryButton = CreateButton("try again", getBrush);
        retryButton.Click += (_, _) => retry();
        var detailsButton = CreateButton("what happened?", getBrush);
        detailsButton.Click += (_, _) =>
            details.Visibility = details.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

        var message = CreateEmpty(text, getBrush);
        message.Margin = new Thickness(0);
        return new StackPanel
        {
            Spacing = 16,
            MaxWidth = ReportWidth,
            Margin = new Thickness(12, 72, 12, 24),
            Children = { message, CreateRow(retryButton, detailsButton), details },
        };
    }

    private static StackPanel CreateRow(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var button in buttons) row.Children.Add(button);
        return row;
    }

    private static Button CreateButton(string text, Func<string, Brush> getBrush) => new()
    {
        Content = new Border
        {
            Background = getBrush("LeafSurfaceBrush"),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 8, 16, 9),
            Child = new TextBlock { Text = text, Foreground = getBrush("LeafTextBrush") },
        },
        Style = (Style)Application.Current.Resources["LeafGhostButtonStyle"],
        Padding = new Thickness(0),
    };
}
