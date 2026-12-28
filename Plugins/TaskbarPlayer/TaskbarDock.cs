using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.Win32;

namespace leaftube.Plugins;

// Keeps a small window on top of an empty part of the Windows taskbar, and follows the taskbar when it hides.
internal sealed class TaskbarDock : IDisposable
{
    private const int EdgeGap = 12;
    private const int VerticalGap = 4;
    private const uint EventForeground = 0x0003;
    private const uint EventLocationChange = 0x800B;
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const long WsPopup = 0x80000000;
    private const long WsCaption = 0x00C00000;
    private const long WsClipSiblings = 0x04000000;
    private const long WsClipChildren = 0x02000000;
    private const long WsExTopmost = 0x00000008;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExNoActivate = 0x08000000;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SwpShowWindow = 0x0040;
    private const uint PreviousWindow = 3;
    private const uint MonitorNearest = 2;
    private const int DwmFramePolicy = 2;
    private const int DwmFrameDisabled = 1;
    private const int DwmCornerPreference = 33;
    private const int DwmCornerSquare = 1;
    private const int DwmBorderColor = 34;
    private const int DwmBorderNone = unchecked((int)0xFFFFFFFE);
    private const int FirstWindows11Build = 22000;
    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly IntPtr hwnd;
    private readonly double width;
    private readonly double maxHeight;
    private readonly WinEventProc onWinEvent;
    private readonly DispatcherTimer checkTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private IntPtr taskbar;
    private IntPtr moveHook;
    private IntPtr foregroundHook;
    private bool isEnabled;
    private bool isHeld;
    private Rect lastBounds;

    public TaskbarDock(IntPtr hwnd, double width, double maxHeight)
    {
        this.hwnd = hwnd;
        this.width = width;
        this.maxHeight = maxHeight;
        onWinEvent = OnWinEvent;
        checkTimer.Tick += OnCheckTick;
        SetWindowLongPtr(hwnd, GwlStyle, unchecked((IntPtr)(WsPopup | WsClipSiblings | WsClipChildren)));
        SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)(WsExToolWindow | WsExNoActivate | WsExTopmost));
        // Windows draws a square line and a shadow around every window. This one is round.
        SetDwmValue(DwmFramePolicy, DwmFrameDisabled);
        SetDwmValue(DwmCornerPreference, DwmCornerSquare);
        SetDwmValue(DwmBorderColor, DwmBorderNone);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    public bool IsShown { get; private set; }

    public event Action? ShownChanged;

    public void SetEnabled(bool isOn)
    {
        if (isEnabled == isOn) return;
        isEnabled = isOn;
        if (isOn)
        {
            foregroundHook = SetWinEventHook(EventForeground, EventForeground, IntPtr.Zero, onWinEvent, 0, 0, 0);
            checkTimer.Start();
        }
        else
        {
            checkTimer.Stop();
            Unhook(ref foregroundHook);
            Unhook(ref moveHook);
            taskbar = IntPtr.Zero;
        }
        Update();
    }

    // While held the window stays where it is, even when the taskbar hides itself.
    public void SetHeld(bool isOn)
    {
        isHeld = isOn;
        if (!isOn) Update();
    }

    public void Dispose()
    {
        SetEnabled(false);
        checkTimer.Tick -= OnCheckTick;
    }

    private void OnCheckTick(object? sender, object e) => Update();

    private void Update()
    {
        if (isHeld && isEnabled) return;
        if (!isEnabled || !TryGetBounds(out var bounds))
        {
            SetShown(false);
            return;
        }

        var isBehind = IsBehindTaskbar();
        if (IsShown && !isBehind && bounds.Equals(lastBounds)) return;
        if (bounds.Right - bounds.Left != lastBounds.Right - lastBounds.Left || bounds.Bottom - bounds.Top != lastBounds.Bottom - lastBounds.Top)
            CutRound(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
        lastBounds = bounds;
        SetWindowPos(hwnd, HwndTopmost, bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top,
            SwpNoActivate | SwpShowWindow | (IsShown && !isBehind ? SwpNoZOrder : 0));
        SetShown(true);
    }

    // A window with its own shape gets no square frame from Windows. The player is drawn 1px smaller, so its smooth edge is kept.
    private void CutRound(int pixelWidth, int pixelHeight) =>
        SetWindowRgn(hwnd, CreateRoundRectRgn(0, 0, pixelWidth + 1, pixelHeight + 1, pixelHeight, pixelHeight), true);

    private void SetDwmValue(int attribute, int value) => _ = DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));

    private void SetShown(bool isShown)
    {
        if (IsShown == isShown) return;
        IsShown = isShown;
        if (!isShown) WindowInterop.ShowWindow(hwnd, WindowInterop.SwHide);
        ShownChanged?.Invoke();
    }

    private bool TryGetBounds(out Rect bounds)
    {
        bounds = default;
        if (!FindTaskbar() || !GetWindowRect(taskbar, out var bar)) return false;
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(taskbar, MonitorNearest), ref monitor)) return false;

        var barHeight = bar.Bottom - bar.Top;
        // Hidden or sliding away. A taskbar on the left or right side has no room for the player.
        var visibleHeight = Math.Min(bar.Bottom, monitor.Bounds.Bottom) - Math.Max(bar.Top, monitor.Bounds.Top);
        if (bar.Right - bar.Left < barHeight || visibleHeight < barHeight / 2) return false;
        if (IsFullScreenAppOpen(monitor.Bounds)) return false;

        var scale = GetDpiForWindow(taskbar) / 96.0;
        var pixelWidth = (int)Math.Round(width * scale);
        var pixelHeight = Math.Min((int)Math.Round(maxHeight * scale), barHeight - (int)(VerticalGap * 2 * scale));
        var gap = (int)(EdgeGap * scale);
        if (FindLeft(bar, pixelWidth, gap) is not int left) return false;
        var top = bar.Top + (barHeight - pixelHeight) / 2;
        bounds = new Rect { Left = left, Top = top, Right = left + pixelWidth, Bottom = top + pixelHeight };
        return true;
    }

    // The left corner when the icons are centered, else the space before the clock. Null when neither is free.
    private int? FindLeft(Rect bar, int pixelWidth, int gap)
    {
        var hasStart = TryGetChildRect("Start", out var start);
        if (hasStart && !IsWidgetsButtonOn() && start.Left - bar.Left >= pixelWidth + gap * 2)
            return bar.Left + gap;
        if (!TryGetChildRect("TrayNotifyWnd", out var tray)) return null;
        var left = tray.Left - gap - pixelWidth;
        // In Windows 10 the list of open apps always reaches the clock, even when its end is empty.
        if (Environment.OSVersion.Version.Build < FirstWindows11Build) return left;
        var iconsRight = TryGetChildRect("MSTaskListWClass", out var icons) ? icons.Right : hasStart ? start.Right : bar.Left;
        return left >= iconsRight + gap ? left : null;
    }

    // Windows puts the weather button in the left corner, and shows it unless this value is 0.
    private static bool IsWidgetsButtonOn() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 1) is not 0;

    private bool FindTaskbar()
    {
        if (taskbar != IntPtr.Zero && IsWindow(taskbar)) return true;
        Unhook(ref moveHook);
        taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return false;
        var thread = GetWindowThreadProcessId(taskbar, out var process);
        moveHook = SetWinEventHook(EventLocationChange, EventLocationChange, IntPtr.Zero, onWinEvent, process, thread, 0);
        return true;
    }

    private bool TryGetChildRect(string childClass, out Rect rect)
    {
        var child = IntPtr.Zero;
        EnumChildWindows(taskbar, IsOther, IntPtr.Zero);
        rect = default;
        return child != IntPtr.Zero && GetWindowRect(child, out rect) && rect.Right > rect.Left;

        // The search goes on while this is true.
        bool IsOther(IntPtr candidate, IntPtr parameter)
        {
            var name = new StringBuilder(64);
            _ = GetClassName(candidate, name, name.Capacity);
            if (name.ToString() != childClass) return true;
            child = candidate;
            return false;
        }
    }

    // Games and full screen videos cover the taskbar and have no title bar. Maximized windows have one.
    private static bool IsFullScreenAppOpen(Rect monitor)
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || !GetWindowRect(foreground, out var rect)) return false;
        if (rect.Left > monitor.Left || rect.Top > monitor.Top || rect.Right < monitor.Right || rect.Bottom < monitor.Bottom) return false;
        if (((long)GetWindowLongPtr(foreground, GwlStyle) & WsCaption) == WsCaption) return false;
        var name = new StringBuilder(64);
        _ = GetClassName(foreground, name, name.Capacity);
        // The desktop, the start menu and the task view are also as big as the screen.
        return name.ToString() is not ("Progman" or "WorkerW" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow");
    }

    private bool IsBehindTaskbar()
    {
        for (var above = GetWindow(hwnd, PreviousWindow); above != IntPtr.Zero; above = GetWindow(above, PreviousWindow))
            if (above == taskbar) return true;
        return false;
    }

    private void OnWinEvent(IntPtr hook, uint winEvent, IntPtr source, int objectId, int childId, uint thread, uint time)
    {
        if (winEvent == EventLocationChange && (source != taskbar || objectId != 0)) return;
        Update();
    }

    private static void Unhook(ref IntPtr hook)
    {
        if (hook != IntPtr.Zero) UnhookWinEvent(hook);
        hook = IntPtr.Zero;
    }

    private delegate void WinEventProc(IntPtr hook, uint winEvent, IntPtr source, int objectId, int childId, uint thread, uint time);

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private record struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Bounds;
        public Rect WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? title);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int size);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint relation);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);
}
