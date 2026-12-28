using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace leaftube;

// A line of theme circles that drops down while the mouse is on a button.
internal sealed class ThemePicker : IDisposable
{
    private const double CircleSize = 28;
    private const double Spacing = 8;
    private const double SidePadding = 8;
    // The half circle at the end shows that the line goes on.
    private const double VisibleCircles = 5.5;
    private const int DropDelayStepMs = 25;

    // Enough time to move the mouse from the button to the line.
    private static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(250);

    private readonly Button button;
    private readonly Border panel;
    private readonly EventCleanup circlesCleanup = new();
    private readonly Func<ThemeChoice, double, EventCleanup, Button> createCircle;
    private readonly StackPanel line = new() { Spacing = Spacing, Padding = new Thickness(SidePadding) };
    private readonly ScrollViewer scroller;
    private readonly Popup popup;
    private readonly DispatcherTimer closeTimer = new() { Interval = CloseDelay };

    public ThemePicker(Button button, Func<ThemeChoice, double, EventCleanup, Button> createCircle)
    {
        this.button = button;
        this.createCircle = createCircle;
        scroller = new ScrollViewer
        {
            Content = line,
            MaxHeight = SidePadding + VisibleCircles * (CircleSize + Spacing),
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };
        panel = new Border
        {
            Child = scroller,
            Background = ThemeService.GetBrush("LeafSurfaceBrush"),
            BorderBrush = ThemeService.GetBrush("LeafBorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(CircleSize / 2 + SidePadding),
        };
        popup = new Popup
        {
            Child = panel,
            PlacementTarget = button,
            DesiredPlacement = PopupPlacementMode.Bottom,
            // Its own window, because the video would cover it otherwise.
            ShouldConstrainToRootBounds = false,
        };

        button.PointerEntered += OnButtonEntered;
        button.PointerExited += OnMouseLeft;
        button.Click += OnButtonClicked;
        panel.PointerEntered += OnPanelEntered;
        panel.PointerExited += OnMouseLeft;
        closeTimer.Tick += OnCloseTick;
    }

    private void OnButtonEntered(object sender, PointerRoutedEventArgs e) => Open();

    private void OnButtonClicked(object sender, RoutedEventArgs e) => Open();

    private void OnPanelEntered(object sender, PointerRoutedEventArgs e) => closeTimer.Stop();

    private void OnMouseLeft(object sender, PointerRoutedEventArgs e) => closeTimer.Start();

    private void OnCloseTick(object? sender, object e) => Close();

    public void Open()
    {
        closeTimer.Stop();
        if (popup.IsOpen) return;
        var themes = ThemeCatalog.List();
        var current = 0;
        foreach (var theme in themes)
        {
            var index = line.Children.Count;
            if (ThemeCatalog.IsSame(theme.Id, ThemeService.Current.Id)) current = index;
            // Circles move by themselves when hovered, so the drop is done by a box around each of them.
            var box = new Grid { Width = CircleSize, Height = CircleSize, Children = { createCircle(theme, CircleSize, circlesCleanup) } };
            MotionHelper.DropIn(box, index * DropDelayStepMs);
            line.Children.Add(box);
        }
        popup.XamlRoot = button.XamlRoot;
        popup.IsOpen = true;
        scroller.UpdateLayout();
        // Puts the current theme in the middle.
        scroller.ChangeView(null, (current + 0.5) * (CircleSize + Spacing) - scroller.ActualHeight / 2, null, true);
    }

    public void Close()
    {
        closeTimer.Stop();
        popup.IsOpen = false;
        circlesCleanup.Run();
        line.Children.Clear();
    }

    public void Dispose()
    {
        Close();
        button.PointerEntered -= OnButtonEntered;
        button.PointerExited -= OnMouseLeft;
        button.Click -= OnButtonClicked;
        panel.PointerEntered -= OnPanelEntered;
        panel.PointerExited -= OnMouseLeft;
        closeTimer.Tick -= OnCloseTick;
    }
}
