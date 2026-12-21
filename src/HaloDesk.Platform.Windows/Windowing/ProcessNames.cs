using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Finds the process that owns a window.</summary>
internal static class ProcessNames
{
    /// <summary>Gets the process name (without <c>.exe</c>) of the window's owner.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns>The name, or empty if it cannot be read (for example an elevated process).</returns>
    public static unsafe string FromWindow(HWND hwnd)
    {
        uint pid;
        if (hwnd.IsNull || PInvoke.GetWindowThreadProcessId(hwnd, &pid) == 0 || pid == 0)
        {
            return string.Empty;
        }

        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process.IsInvalid)
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[1024];
        var size = (uint)buffer.Length;
        return PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref size)
            ? Path.GetFileNameWithoutExtension(buffer[..(int)size].ToString())
            : string.Empty;
    }
}
