using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace leaftube.UI.Helpers;

// A menu in the look of the app. The menus of Windows cannot have icons next to each other, or a list that scrolls inside.
internal sealed class CardMenu
{
    private const double MenuWidth = 250;
    private const double RowHeight = 34;
    private const double IconHeight = 38;
    private const double IconGap = 5;
    private const double DividerSize = 1;
    // The half row shows that the list goes on.
    private const double ShownListRows = 5.5;

    private readonly StackPanel content = new() { Width = MenuWidth };
    private readonly Flyout flyout;

    public CardMenu()
    {
        flyout = new Flyout
        {
            Content = content,
            FlyoutPresenterStyle = (Style)Application.Current.Resources["LeafCardMenuPresenterStyle"],
        };
        flyout.Closed += OnClosed;
    }

    // What has to be unsubscribed when the menu closes.
    public EventCleanup Cleanup { get; } = new();
    public UIElement Content => content;

    // Icons on one line with a divider between them. The menu stays open, so the icon can show what changed.
    public void AddIcons(params CardMenuIcon[] icons)
    {
        var row = new Grid { Height = IconHeight };
        for (var index = 0; index < icons.Length; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var button = icons[index].Button;
            // As wide as its column, with the same gap to the divider on both sides. The divider is the first pixel of a column.
            button.Width = double.NaN;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(index == 0 ? IconGap : IconGap + DividerSize, 0, IconGap, 0);
            if (icons[index].Clicked is { } clicked) Cleanup.Click(button, clicked);
            Grid.SetColumn(button, index);
            row.Children.Add(button);
            if (index == 0) continue;
            var divider = CreateDivider();
            divider.Width = DividerSize;
            divider.Height = 18;
            divider.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(divider, index);
            row.Children.Add(divider);
        }
        content.Children.Add(row);
    }

    public void AddDivider()
    {
        var divider = CreateDivider();
        divider.Height = DividerSize;
        divider.Margin = new Thickness(8, 5, 8, 5);
        content.Children.Add(divider);
    }

    public void AddNote(string text) => content.Children.Add(new TextBlock
    {
        Text = text,
        FontSize = 12,
        Margin = new Thickness(12, 4, 12, 4),
        Foreground = ThemeService.GetBrush("LeafMutedTextBrush"),
        TextWrapping = TextWrapping.Wrap,
    });

    // A click closes the menu first.
    public CardMenuRow AddRow(string text, Action clicked, string brushKey = "LeafTextBrush")
    {
        var row = CreateRow(text, clicked, brushKey);
        content.Children.Add(row.Button);
        return row;
    }

    // Rows that scroll when there are many of them. Fill it with AddTo.
    public StackPanel AddList()
    {
        var rows = new StackPanel();
        content.Children.Add(new ScrollViewer
        {
            Content = rows,
            MaxHeight = RowHeight * ShownListRows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled,
        });
        return rows;
    }

    public CardMenuRow AddTo(StackPanel list, string text, Action clicked)
    {
        var row = CreateRow(text, clicked, "LeafTextBrush");
        list.Children.Add(row.Button);
        return row;
    }

    // Without a position it opens above the element.
    public void Show(FrameworkElement target, Point? position, string? fontFamily)
    {
        FontHelper.Apply(content, fontFamily);
        CardFlyout.Show(flyout, target, position is null ? FlyoutPlacementMode.Top : FlyoutPlacementMode.BottomEdgeAlignedLeft, position);
    }

    public void Hide() => flyout.Hide();

    private CardMenuRow CreateRow(string text, Action clicked, string brushKey)
    {
        var row = new CardMenuRow(text, brushKey) { Button = { Width = MenuWidth, Height = RowHeight } };
        Cleanup.Click(row.Button, OnClicked);
        return row;

        void OnClicked(object sender, RoutedEventArgs e)
        {
            Hide();
            clicked();
        }
    }

    private static Rectangle CreateDivider() => new() { Fill = ThemeService.GetBrush("LeafBorderBrush") };

    private void OnClosed(object? sender, object e)
    {
        flyout.Closed -= OnClosed;
        Cleanup.Run();
    }
}

internal sealed class CardMenuIcon
{
    private readonly leaftube.LeafIcon icon;

    public CardMenuIcon(string iconName)
    {
        icon = new leaftube.LeafIcon { Icon = iconName, IconSize = 17 };
        Button = new Button { Style = (Style)Application.Current.Resources["LeafIconButtonStyle"], Height = 34, IsTabStop = true, Content = icon };
    }

    public Button Button { get; }
    // Set it before the icon is added to a menu.
    public RoutedEventHandler? Clicked { get; set; }

    public void Show(string text, string brushKey, bool isEnabled = true)
    {
        icon.BrushKey = brushKey;
        Button.IsEnabled = isEnabled;
        Button.Opacity = isEnabled ? 1 : 0.4;
        ToolTipService.SetToolTip(Button, text);
        AutomationProperties.SetName(Button, text);
    }
}

internal sealed class CardMenuRow
{
    private readonly FontIcon check = new() { Glyph = "\uE73E", FontSize = 12, Foreground = ThemeService.GetBrush("LeafTextBrush"), Visibility = Visibility.Collapsed };

    public CardMenuRow(string text, string brushKey)
    {
        var name = new TextBlock { Text = text, FontSize = 14, Foreground = ThemeService.GetBrush(brushKey), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var line = new Grid { Margin = new Thickness(12, 0, 12, 0), ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(check, 1);
        line.Children.Add(name);
        line.Children.Add(check);
        Button = new Button
        {
            Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsTabStop = true,
            Content = line,
        };
        AutomationProperties.SetName(Button, text);
    }

    public Button Button { get; }

    public bool IsChecked
    {
        get => check.Visibility == Visibility.Visible;
        set => check.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }
}
