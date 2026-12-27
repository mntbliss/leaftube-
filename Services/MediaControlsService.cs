using System.Runtime.InteropServices;
using Windows.Media;
using Windows.Storage.Streams;
using leaftube.Helpers;
using leaftube.Models;
using Microsoft.UI.Xaml;
using WinRT;

namespace leaftube.Services;

public sealed class MediaControlsService : IDisposable
{
    private readonly Window window;
    private readonly Func<Task> playPause;
    private readonly Func<Task> next;
    private readonly Func<Task> previous;
    private SystemMediaTransportControls? transportControls;
    private ITaskbarList3? taskbarList;
    private bool isThumbnailReady;
    private string lastTitle = "";

    public MediaControlsService(Window window, Func<Task> playPause, Func<Task> next, Func<Task> previous)
    {
        this.window = window;
        this.playPause = playPause;
        this.next = next;
        this.previous = previous;
    }

    public void Initialize()
    {
        try
        {
            var hwnd = WindowInterop.GetHwnd(window);
            var factory = GetSmtcInterop();
            var iid = new Guid("99FA3FF4-1742-42A6-902E-087D41F965EC");
            var nativeControl = factory.GetForWindow(hwnd, ref iid);
            transportControls = MarshalInspectable<SystemMediaTransportControls>.FromAbi(nativeControl);
            transportControls.IsEnabled = true;
            transportControls.IsPlayEnabled = true;
            transportControls.IsPauseEnabled = true;
            transportControls.IsNextEnabled = true;
            transportControls.IsPreviousEnabled = true;
            transportControls.ButtonPressed += OnTransportButtonPressed;
        }
        catch
        {
            transportControls = null;
        }

        try
        {
            taskbarList = (ITaskbarList3)new TaskbarList();
            taskbarList.HrInit();
        }
        catch
        {
            taskbarList = null;
        }
    }

    public void EnsureThumbnailButtons()
    {
        if (isThumbnailReady || taskbarList is null) return;
        try
        {
            var hwnd = WindowInterop.GetHwnd(window);
            var buttons = new[]
            {
                CreateThumbButton(1, "Previous"),
                CreateThumbButton(2, "Play/Pause"),
                CreateThumbButton(3, "Next"),
            };
            taskbarList.ThumbBarAddButtons(hwnd, (uint)buttons.Length, buttons);
            isThumbnailReady = true;
        }
        catch
        {
            isThumbnailReady = false;
        }
    }

    public bool HandleWindowMessage(uint message, IntPtr wParam)
    {
        const uint WmCommand = 0x0111;
        const int ThumbButtonClicked = 0x1800;
        if (message != WmCommand) return false;
        var commandId = (int)(wParam.ToInt64() & 0xFFFF);
        var notification = (int)((wParam.ToInt64() >> 16) & 0xFFFF);
        if (notification != ThumbButtonClicked) return false;
        if (commandId == 1) _ = previous();
        else if (commandId == 2) _ = playPause();
        else if (commandId == 3) _ = next();
        else return false;
        return true;
    }

    public async Task UpdateAsync(NowPlaying? nowPlaying)
    {
        if (transportControls is null || nowPlaying is null) return;
        try
        {
            transportControls.PlaybackStatus = nowPlaying.IsPaused
                ? MediaPlaybackStatus.Paused
                : MediaPlaybackStatus.Playing;
            var updater = transportControls.DisplayUpdater;
            updater.Type = MediaPlaybackType.Music;
            updater.MusicProperties.Title = string.IsNullOrWhiteSpace(nowPlaying.Title) ? "leaftube" : nowPlaying.Title;
            updater.MusicProperties.Artist = nowPlaying.Channel ?? "";
            if (!string.IsNullOrWhiteSpace(nowPlaying.ThumbnailUrl) && nowPlaying.Title != lastTitle)
            {
                lastTitle = nowPlaying.Title;
                try
                {
                    if (Uri.TryCreate(nowPlaying.ThumbnailUrl, UriKind.Absolute, out var thumbnailUri))
                        updater.Thumbnail = RandomAccessStreamReference.CreateFromUri(thumbnailUri);
                }
                catch
                {
                }
            }
            updater.Update();
        }
        catch
        {
        }
        await Task.CompletedTask;
    }

    private async void OnTransportButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        if (args.Button == SystemMediaTransportControlsButton.Play || args.Button == SystemMediaTransportControlsButton.Pause)
            await playPause();
        else if (args.Button == SystemMediaTransportControlsButton.Next)
            await next();
        else if (args.Button == SystemMediaTransportControlsButton.Previous)
            await previous();
    }

    private static ThumbButton CreateThumbButton(uint id, string tooltip)
    {
        return new ThumbButton
        {
            dwMask = ThumbButtonMask.Tooltip | ThumbButtonMask.Flags,
            iId = id,
            szTip = tooltip,
            dwFlags = ThumbButtonFlags.Enabled,
        };
    }

    public void Dispose()
    {
        if (transportControls is not null)
            transportControls.ButtonPressed -= OnTransportButtonPressed;
    }

    private static ISystemMediaTransportControlsInterop GetSmtcInterop()
    {
        var className = "Windows.Media.SystemMediaTransportControls";
        var iid = typeof(ISystemMediaTransportControlsInterop).GUID;
        var hr = RoGetActivationFactory(className, ref iid, out var factory);
        if (hr != 0) Marshal.ThrowExceptionForHR(hr);
        return (ISystemMediaTransportControlsInterop)factory;
    }

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int RoGetActivationFactory(
        [MarshalAs(UnmanagedType.HString)] string activatableClassId,
        [In] ref Guid iid,
        [MarshalAs(UnmanagedType.IUnknown)] out object factory);

    [ComImport]
    [Guid("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISystemMediaTransportControlsInterop
    {
        IntPtr GetForWindow(IntPtr appWindow, [In] ref Guid riid);
    }

    [ComImport]
    [Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    private class TaskbarList
    {
    }

    [ComImport]
    [Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fFullscreen);
        void SetProgressValue(IntPtr hwnd, ulong ullCompleted, ulong ullTotal);
        void SetProgressState(IntPtr hwnd, int tbpFlags);
        void RegisterTab(IntPtr hwndTab, IntPtr hwndMDI);
        void UnregisterTab(IntPtr hwndTab);
        void SetTabOrder(IntPtr hwndTab, IntPtr hwndInsertBefore);
        void SetTabActive(IntPtr hwndTab, IntPtr hwndMDI, uint dwReserved);
        void ThumbBarAddButtons(IntPtr hwnd, uint cButtons, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] pButtons);
        void ThumbBarUpdateButtons(IntPtr hwnd, uint cButtons, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] pButtons);
        void ThumbBarSetImageList(IntPtr hwnd, IntPtr himl);
        void SetOverlayIcon(IntPtr hwnd, IntPtr hIcon, [MarshalAs(UnmanagedType.LPWStr)] string pszDescription);
        void SetThumbnailTooltip(IntPtr hwnd, [MarshalAs(UnmanagedType.LPWStr)] string pszTip);
        void SetThumbnailClip(IntPtr hwnd, IntPtr prcClip);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ThumbButton
    {
        public ThumbButtonMask dwMask;
        public uint iId;
        public uint iBitmap;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szTip;
        public ThumbButtonFlags dwFlags;
    }

    [Flags]
    private enum ThumbButtonMask
    {
        Bitmap = 0x1,
        Icon = 0x2,
        Tooltip = 0x4,
        Flags = 0x8,
    }

    [Flags]
    private enum ThumbButtonFlags
    {
        Enabled = 0x0,
        Disabled = 0x1,
        DismissOnClick = 0x2,
        NoBackground = 0x4,
        Hidden = 0x8,
        NonInteractive = 0x10,
    }
}
