using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;

namespace leaftube.UI.Helpers;

// Asks for the name of a playlist next to an element, and for one of a few choices when there are any.
internal static class NameFlyout
{
    private const double ContentWidth = 290;

    // The action gets the name and the id of the choice. It returns what went wrong, or null when it worked.
    public static void Show(FrameworkElement target, string startName, string confirmText, (string Id, string Name)[] choices, string? fontFamily, Func<string, string, Task<string?>> action)
    {
        var flyout = new Flyout
        {
            FlyoutPresenterStyle = (Style)Application.Current.Resources["LeafFlyoutPresenterStyle"],
        };
        var cleanup = new EventCleanup();
        var content = Create(startName, confirmText, choices, SaveAsync, cleanup, out var name);
        flyout.Content = content;
        flyout.Opened += OnOpened;
        flyout.Closed += OnClosed;
        FontHelper.Apply(content, fontFamily);
        CardFlyout.Show(flyout, target, FlyoutPlacementMode.Bottom);

        async Task<string?> SaveAsync(string text, string choice)
        {
            var problem = await action(text, choice);
            if (problem is null) flyout.Hide();
            return problem;
        }

        void OnOpened(object? sender, object e)
        {
            name.Focus(FocusState.Programmatic);
            name.SelectAll();
        }

        void OnClosed(object? sender, object e)
        {
            flyout.Opened -= OnOpened;
            flyout.Closed -= OnClosed;
            cleanup.Run();
        }
    }

    // The choices are part of the card. A dropdown opens a window of its own, and after it the name could not be typed anymore.
    internal static StackPanel Create(string startName, string confirmText, (string Id, string Name)[] choices, Func<string, string, Task<string?>> save, EventCleanup cleanup, out TextBox name)
    {
        var box = name = new TextBox { Text = startName, PlaceholderText = "playlist name", MaxLength = 150, Foreground = ThemeService.GetBrush("LeafTextBrush") };
        // Only for when it did not work.
        var note = new TextBlock { FontSize = 12, Foreground = ThemeService.GetBrush("LeafMutedTextBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        var confirm = CardFlyout.CreateMainButton(confirmText);
        confirm.HorizontalAlignment = HorizontalAlignment.Right;
        var content = new StackPanel
        {
            Width = ContentWidth,
            Spacing = 8,
            Children = { new Border { Child = box, Background = ThemeService.GetBrush("LeafBackgroundBrush"), CornerRadius = new CornerRadius(10) } },
        };
        var chosen = choices.Length > 0 ? choices[0].Id : "";
        if (choices.Length > 0) content.Children.Add(CreateChoices(choices, OnChosen, cleanup));
        content.Children.Add(note);
        content.Children.Add(confirm);
        cleanup.Click(confirm, OnConfirmClicked);
        box.KeyDown += OnNameKeyDown;
        cleanup.Add(StopKeys);
        return content;

        void OnChosen(string id) => chosen = id;

        async void OnConfirmClicked(object sender, RoutedEventArgs e) => await ConfirmAsync();

        async void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != Windows.System.VirtualKey.Enter) return;
            e.Handled = true;
            await ConfirmAsync();
        }

        void StopKeys() => box.KeyDown -= OnNameKeyDown;

        async Task ConfirmAsync()
        {
            var text = box.Text.Trim();
            if (text.Length == 0 || !confirm.IsEnabled) return;
            confirm.IsEnabled = false;
            if (await save(text, chosen) is not { } problem) return;
            note.Text = problem;
            note.Visibility = Visibility.Visible;
            confirm.IsEnabled = true;
        }
    }

    // The first one is chosen at the start.
    private static StackPanel CreateChoices((string Id, string Name)[] choices, Action<string> chosen, EventCleanup cleanup)
    {
        var rows = new StackPanel();
        var dots = new List<Ellipse>();
        foreach (var (id, text) in choices)
        {
            var dot = new Ellipse { Width = 8, Height = 8, Fill = ThemeService.GetBrush("LeafTextBrush"), Opacity = dots.Count == 0 ? 1 : 0 };
            dots.Add(dot);
            var ring = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1.5),
                BorderBrush = ThemeService.GetBrush("LeafTextBrush"),
                Child = dot,
            };
            var button = new Button
            {
                Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Width = ContentWidth,
                Height = 32,
                IsTabStop = true,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Margin = new Thickness(8, 0, 0, 0),
                    Children = { ring, new TextBlock { Text = text, FontSize = 13, Foreground = ThemeService.GetBrush("LeafTextBrush"), VerticalAlignment = VerticalAlignment.Center } },
                },
            };
            AutomationProperties.SetName(button, text);
            cleanup.Click(button, OnClicked);
            rows.Children.Add(button);

            void OnClicked(object sender, RoutedEventArgs e)
            {
                foreach (var other in dots) other.Opacity = other == dot ? 1 : 0;
                chosen(id);
            }
        }
        return rows;
    }
}
