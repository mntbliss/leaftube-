using System.Runtime.InteropServices;
using leaftube.Plugins;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;

namespace leaftube.UI;

// The menu of the tray icon. The one of Windows cannot have the colors and the font of the app.
// It is made once and only hidden afterwards, so it opens fast.
internal sealed class TrayMenuWindow : Window
{
    private const double MenuWidth = 156;
    private const double ItemHeight = 36;
    private const double MenuPadding = 6;
    private const double MenuHeight = ItemHeight * 2 + MenuPadding * 2 + 2;
    private const double GapToMouse = 6;
    private const double DefaultDpi = 96;

    private readonly TransparentBackdrop backdrop = new();
    private readonly Border card;
    private readonly Button open;
    private readonly Button exit;

    public TrayMenuWindow()
    {
        open = CreateItem("open (´• ω •`)", "LeafTextBrush");
        exit = CreateItem("exit (´;ω;`)", "LeafDangerBrush");
        card = new Border
        {
            Background = ThemeService.GetBrush("LeafSurfaceBrush"),
            BorderBrush = ThemeService.GetBrush("LeafBorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(MenuPadding - 1),
            Child = new StackPanel { Spacing = 2, Children = { open, exit } },
        };
        Content = card;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.SetBorderAndTitleBar(false, false);
            WindowChromeHelper.RemoveFrame(this);
            // Removing the frame would undo it.
            presenter.IsAlwaysOnTop = true;
        }
        AppWindow.IsShownInSwitchers = false;
        backdrop.Attach(WindowInterop.GetHwnd(this));
        SystemBackdrop = backdrop;
        open.Click += OnOpenClicked;
        exit.Click += OnExitClicked;
        card.KeyDown += OnKeyDown;
        Activated += OnActivated;
        Closed += OnClosed;
    }

    public event Action? OpenRequested;
    public event Action? ExitRequested;

    public void ShowAtMouse(string? fontFamily)
    {
        if (!GetCursorPos(out var mouse)) return;
        ThemeService.ApplyElementTheme(card);
        FontHelper.Apply(card, fontFamily);
        var hwnd = WindowInterop.GetHwnd(this);
        // First to the right screen, because each can have its own scale.
        AppWindow.Move(mouse);
        var scale = GetDpiForWindow(hwnd) / DefaultDpi;
        var area = DisplayArea.GetFromPoint(mouse, DisplayAreaFallback.Nearest).WorkArea;
        var place = PlaceAt(mouse, area, scale);
        AppWindow.Move(new PointInt32(place.X, place.Y));
        AppWindow.ResizeClient(new SizeInt32(place.Width, place.Height));
        Activate();
        // Without it a click somewhere else would not close the menu.
        SetForegroundWindow(hwnd);
        // So the arrow keys and enter work. As if it was clicked, because otherwise it gets a line around it before any key is pressed.
        open.Focus(FocusState.Pointer);
        MotionHelper.DropIn(card, 0);
    }

    // Above the mouse, or below it when there is no room, and never over the taskbar.
    internal static RectInt32 PlaceAt(PointInt32 mouse, RectInt32 area, double scale)
    {
        var width = (int)Math.Ceiling(MenuWidth * scale);
        var height = (int)Math.Ceiling(MenuHeight * scale);
        var gap = (int)Math.Round(GapToMouse * scale);
        var top = mouse.Y - gap - height;
        if (top < area.Y) top = mouse.Y + gap;
        return new RectInt32(
            Math.Clamp(mouse.X, area.X + gap, Math.Max(area.X + gap, area.X + area.Width - width - gap)),
            Math.Clamp(top, area.Y + gap, Math.Max(area.Y + gap, area.Y + area.Height - height - gap)),
            width,
            height);
    }

    private static Button CreateItem(string text, string brushKey) => new()
    {
        Style = (Style)Application.Current.Resources["LeafIconButtonStyle"],
        Width = MenuWidth - MenuPadding * 2,
        Height = ItemHeight,
        IsTabStop = true,
        // Shows where you are when you use the keyboard.
        UseSystemFocusVisuals = true,
        FocusVisualPrimaryBrush = ThemeService.GetBrush("LeafAccentBrush"),
        FocusVisualSecondaryBrush = ThemeService.GetBrush("LeafSurfaceBrush"),
        FocusVisualMargin = new Thickness(0),
        // As wide as the button, so the text starts on the left.
        Content = new TextBlock { Text = text, FontSize = 14, Width = MenuWidth - MenuPadding * 2 - 24, Foreground = ThemeService.GetBrush(brushKey) },
    };

    private void OnOpenClicked(object sender, RoutedEventArgs e)
    {
        AppWindow.Hide();
        OpenRequested?.Invoke();
    }

    private void OnExitClicked(object sender, RoutedEventArgs e)
    {
        AppWindow.Hide();
        ExitRequested?.Invoke();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape) AppWindow.Hide();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) AppWindow.Hide();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        open.Click -= OnOpenClicked;
        exit.Click -= OnExitClicked;
        card.KeyDown -= OnKeyDown;
        Activated -= OnActivated;
        Closed -= OnClosed;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PointInt32 point);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
