using System.Runtime.InteropServices;
using leaftube.Helpers;
using Microsoft.UI.Xaml;

namespace leaftube.Services;

public sealed class TrayService : IDisposable
{
    private const int WmTray = 0x8001;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmRButtonUp = 0x0205;
    private const int NimAdd = 0;
    private const int NimDelete = 2;
    private const int NifMessage = 0x01;
    private const int NifIcon = 0x02;
    private const int NifTip = 0x04;
    private const int MfString = 0x0000;
    private const int MfSeparator = 0x0800;
    private const int TpmReturnCmd = 0x0100;
    private const int IdOpen = 1001;
    private const int IdExit = 1002;

    private readonly Window window;
    private readonly Action showWindow;
    private readonly Action exitApp;
    private NotifyIconData iconData;
    private bool isCreated;
    private IntPtr iconHandle;

    public TrayService(Window window, Action showWindow, Action exitApp)
    {
        this.window = window;
        this.showWindow = showWindow;
        this.exitApp = exitApp;
    }

    public void Create()
    {
        if (isCreated) return;
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        iconHandle = File.Exists(iconPath)
            ? LoadImage(IntPtr.Zero, iconPath, 1, 16, 16, 0x00000010)
            : LoadIcon(IntPtr.Zero, 32512);

        iconData = new NotifyIconData
        {
            cbSize = Marshal.SizeOf<NotifyIconData>(),
            hWnd = WindowInterop.GetHwnd(window),
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTray,
            hIcon = iconHandle,
            szTip = "leaftube 🌿",
        };
        Shell_NotifyIcon(NimAdd, ref iconData);
        isCreated = true;
    }

    public bool HandleWindowMessage(uint message, IntPtr lParam)
    {
        if (!isCreated || message != WmTray) return false;
        var mouseMessage = lParam.ToInt32();
        if (mouseMessage == WmLButtonDblClk)
        {
            showWindow();
            return true;
        }
        if (mouseMessage == WmRButtonUp)
        {
            ShowMenu();
            return true;
        }
        return false;
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, MfString, IdOpen, "open 🌿");
        AppendMenu(menu, MfSeparator, 0, string.Empty);
        AppendMenu(menu, MfString, IdExit, "exit 💔");
        GetCursorPos(out var point);
        var hwnd = WindowInterop.GetHwnd(window);
        SetForegroundWindow(hwnd);
        var command = TrackPopupMenu(menu, TpmReturnCmd, point.X, point.Y, 0, hwnd, IntPtr.Zero);
        DestroyMenu(menu);
        if (command == IdOpen) showWindow();
        if (command == IdExit) exitApp();
    }

    public void Dispose()
    {
        if (!isCreated) return;
        Shell_NotifyIcon(NimDelete, ref iconData);
        if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
        isCreated = false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, int type, int cx, int cy, int fuLoad);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, int lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, int uFlags, int uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr hMenu, int uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);
}
