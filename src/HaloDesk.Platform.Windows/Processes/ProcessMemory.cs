using System.Runtime;
using Windows.Win32;

namespace HaloDesk.Platform.Windows.Processes;

/// <summary>Gives memory back to Windows while HaloDesk sits idle in the tray.</summary>
public static class ProcessMemory
{
    /// <summary>
    /// Compacts the managed heap and removes this process's pages from its working set. Windows keeps them on the standby
    /// list, so touching them again (the next ring) is a cheap soft fault, not a disk read.
    /// </summary>
    public static void TrimIdle()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();

        // (SIZE_T)-1 for both sizes empties the working set.
        PInvoke.SetProcessWorkingSetSizeEx(PInvoke.GetCurrentProcess(), nuint.MaxValue, nuint.MaxValue, 0);
    }
}
