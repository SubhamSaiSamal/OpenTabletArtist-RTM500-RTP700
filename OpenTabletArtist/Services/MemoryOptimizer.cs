using System;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace OpenTabletArtist.Services;

/// <summary>
/// Compacts managed heaps (including LOH) and hints the OS to trim cold working-set pages when the
/// app enters or returns to tray-idle mode, reducing resident Task Manager memory while idle.
/// </summary>
internal static class MemoryOptimizer
{
    public static void TrimBackgroundMemory()
    {
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
        catch
        {
            // Best-effort compaction.
        }

        if (OperatingSystem.IsWindows())
            TrimWindowsWorkingSet();
    }

    [SupportedOSPlatform("windows")]
    private static void TrimWindowsWorkingSet()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            SetProcessWorkingSetSize(proc.Handle, -1, -1);
        }
        catch
        {
            // Best-effort working-set trim.
        }
    }

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, nint dwMinimumWorkingSetSize, nint dwMaximumWorkingSetSize);
}
