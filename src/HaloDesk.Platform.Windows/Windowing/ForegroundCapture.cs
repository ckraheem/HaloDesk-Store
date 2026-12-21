using System.Runtime.InteropServices;
using HaloDesk.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Reads the foreground window, its process, the cursor and the monitor under it. All calls are fast and non-blocking.</summary>
public sealed class ForegroundCapture : IForegroundCapture
{
    /// <inheritdoc />
    public ForegroundSnapshot Capture()
    {
        var hwnd = PInvoke.GetForegroundWindow();
        var cursor = GetCursorPosition();
        var (workArea, dpi) = GetMonitor(cursor);
        return new ForegroundSnapshot(hwnd, ProcessNames.FromWindow(hwnd), GetTitle(hwnd), GetClassName(hwnd), cursor, workArea, dpi);
    }

    /// <inheritdoc />
    public Point GetCursorPosition() => PInvoke.GetCursorPos(out var pt) ? new Point(pt.X, pt.Y) : default;

    /// <inheritdoc />
    public (Rect WorkArea, uint Dpi) GetMonitor(Point point)
    {
        var monitor = PInvoke.MonitorFromPoint(new System.Drawing.Point(point.X, point.Y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        var work = PInvoke.GetMonitorInfo(monitor, ref info)
            ? Rect.FromEdges(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom)
            : Rect.Empty;

        uint dpi = 96;
        if (OperatingSystem.IsWindowsVersionAtLeast(8, 1)
            && PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _).Succeeded)
        {
            dpi = dpiX;
        }

        return (work, dpi);
    }

    private static unsafe string GetTitle(HWND hwnd)
    {
        var length = PInvoke.GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var buffer = new char[Math.Min(length + 1, 1024)];
        fixed (char* p = buffer)
        {
            var copied = PInvoke.GetWindowText(hwnd, p, buffer.Length);
            return new string(p, 0, Math.Max(0, copied));
        }
    }

    private static unsafe string GetClassName(HWND hwnd)
    {
        Span<char> buffer = stackalloc char[256];
        fixed (char* p = buffer)
        {
            var length = PInvoke.GetClassName(hwnd, p, buffer.Length);
            return length > 0 ? new string(p, 0, length) : string.Empty;
        }
    }

}
