using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

// Opens the small cards of the app, so they all move the same way.
internal static class CardFlyout
{
    public const double ButtonWidth = 88;

    private static int openCount;

    // The border of the video is a window above the app, so it has to go away while a card is open.
    public static event Action? OpenChanged;
    public static bool IsAnyOpen => openCount > 0;

    // With a position it opens there, without one it opens next to the element.
    public static void Show(Flyout flyout, FrameworkElement target, FlyoutPlacementMode placement, Windows.Foundation.Point? position = null)
    {
        var content = (FrameworkElement)flyout.Content;
        var isCounted = false;
        // The animation of Windows is not the same for every place a card can open at.
        flyout.AreOpenCloseAnimationsEnabled = false;
        content.Loaded += OnLoaded;
        flyout.Closed += OnClosed;
        flyout.ShowAt(target, new FlyoutShowOptions { Position = position, Placement = placement });

        // Comes before the card is seen for the first time.
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            content.Loaded -= OnLoaded;
            if (FindPresenter(content) is { } presenter) MotionHelper.CardIn(presenter);
            isCounted = true;
            Count(1);
        }

        void OnClosed(object? sender, object e)
        {
            content.Loaded -= OnLoaded;
            flyout.Closed -= OnClosed;
            if (isCounted) Count(-1);
        }
    }

    // The button of a card that does what the card is about.
    public static Button CreateMainButton(string text, bool isDanger = false)
    {
        var fill = ThemeService.GetBrush(isDanger ? "LeafDangerFillBrush" : "LeafAccentBrush");
        return new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources["LeafFilledButtonStyle"],
            MinWidth = ButtonWidth,
            Background = fill,
            Foreground = isDanger
                ? new SolidColorBrush(Microsoft.UI.Colors.White)
                : ThemeService.MostReadable(fill, ThemeService.GetBrush("LeafTextBrush"), ThemeService.GetBrush("LeafBackgroundBrush")),
        };
    }

    private static void Count(int change)
    {
        openCount += change;
        OpenChanged?.Invoke();
    }

    private static FlyoutPresenter? FindPresenter(DependencyObject? node)
    {
        while (node is not null and not FlyoutPresenter) node = VisualTreeHelper.GetParent(node);
        return node as FlyoutPresenter;
    }
}
