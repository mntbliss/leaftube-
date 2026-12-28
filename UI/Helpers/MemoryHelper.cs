using System.Runtime.InteropServices;

namespace leaftube.UI.Helpers;

internal static class MemoryHelper
{
    private const int HeapOptimizeResources = 3;
    // How long .NET needs to let go of the parts of a closed page after it found them.
    private const int ReleaseMs = 300;

    // .NET does not see how much memory the covers and cards of a closed page use, so on its own it frees them much too late.
    // Windows then keeps the free space for the app, unless it is asked to take it back.
    public static async Task FreeUnusedAsync()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
        await Task.Delay(ReleaseMs);
        await Task.Run(ReturnFreeSpace);
    }

    private static void ReturnFreeSpace()
    {
        var options = new HeapOptions { Version = 1 };
        // Without a heap it is for all of them. When it fails, the app only keeps more memory.
        HeapSetInformation(IntPtr.Zero, HeapOptimizeResources, ref options, (nuint)Marshal.SizeOf<HeapOptions>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HeapOptions
    {
        public uint Version;
        public uint Flags;
    }

    [DllImport("kernel32.dll")]
    private static extern bool HeapSetInformation(IntPtr heap, int informationClass, ref HeapOptions options, nuint size);
}
