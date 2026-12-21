using System.ComponentModel;
using System.Runtime.InteropServices;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Imaging;
using HaloDesk.Core.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace HaloDesk.Platform.Windows.Capture;

/// <summary>
/// GDI screen capture. HaloDesk is per-monitor DPI v2 aware, so the screen DC, monitor rectangles and DWM frame bounds are all
/// in physical pixels and line up on mixed-DPI setups without any scaling.
/// </summary>
public sealed class ScreenCapture : IScreenCapture
{
    private const uint MonitorInfoPrimary = 1; // MONITORINFOF_PRIMARY

    private static readonly unsafe MONITORENUMPROC MonitorCallback = OnMonitor; // Rooted for the lifetime of the process.

    /// <inheritdoc />
    public unsafe IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        var handle = GCHandle.Alloc(monitors);
        try
        {
            PInvoke.EnumDisplayMonitors(HDC.Null, null, MonitorCallback, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return [.. monitors.OrderByDescending(m => m.IsPrimary)];
    }

    /// <inheritdoc />
    public unsafe PixelBuffer Capture(Rect bounds)
    {
        if (bounds.IsEmpty)
        {
            throw new ArgumentException("The capture region is empty.", nameof(bounds));
        }

        var screen = PInvoke.GetDC(HWND.Null);
        if (screen.IsNull)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not read the screen.");
        }

        var memory = PInvoke.CreateCompatibleDC(screen);
        try
        {
            var info = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)sizeof(BITMAPINFOHEADER),
                    biWidth = bounds.Width,
                    biHeight = -bounds.Height, // Negative: top-down rows.
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0, // BI_RGB
                },
            };

            void* bits;
            var bitmap = PInvoke.CreateDIBSection(memory, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
            if (bitmap.IsNull)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not allocate the screenshot.");
            }

            try
            {
                var previous = PInvoke.SelectObject(memory, (HGDIOBJ)bitmap.Value);

                // CAPTUREBLT includes layered windows (menus, tooltips, translucent apps).
                var copied = PInvoke.BitBlt(memory, 0, 0, bounds.Width, bounds.Height, screen, bounds.Left, bounds.Top, ROP_CODE.SRCCOPY | ROP_CODE.CAPTUREBLT);
                PInvoke.GdiFlush();
                PInvoke.SelectObject(memory, previous);
                if (!copied)
                {
                    throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not copy the screen.");
                }

                var stride = bounds.Width * PixelBuffer.BytesPerPixel;
                var pixels = new byte[stride * bounds.Height];
                new ReadOnlySpan<byte>(bits, pixels.Length).CopyTo(pixels);

                // GDI leaves the alpha byte undefined; screenshots are opaque.
                for (var i = 3; i < pixels.Length; i += PixelBuffer.BytesPerPixel)
                {
                    pixels[i] = 0xFF;
                }

                return new PixelBuffer(bounds.Width, bounds.Height, stride, pixels);
            }
            finally
            {
                PInvoke.DeleteObject((HGDIOBJ)bitmap.Value);
            }
        }
        finally
        {
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }

    /// <inheritdoc />
    public unsafe Rect? GetWindowBounds(nint hwnd)
    {
        var window = (HWND)hwnd;
        if (window.IsNull || !PInvoke.IsWindow(window) || !PInvoke.IsWindowVisible(window) || PInvoke.IsIconic(window))
        {
            return null;
        }

        RECT frame;
        if (PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &frame, (uint)sizeof(RECT)).Failed)
        {
            return null;
        }

        var bounds = Rect.FromEdges(frame.left, frame.top, frame.right, frame.bottom);
        return bounds.IsEmpty ? null : bounds;
    }

    /// <inheritdoc />
    public Point GetCursorPosition() => PInvoke.GetCursorPos(out var pt) ? new Point(pt.X, pt.Y) : default;

    private static unsafe BOOL OnMonitor(HMONITOR monitor, HDC dc, RECT* clip, LPARAM data)
    {
        var list = (List<MonitorInfo>)GCHandle.FromIntPtr(data).Target!;
        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            return true;
        }

        uint dpi = 96;
        if (OperatingSystem.IsWindowsVersionAtLeast(8, 1)
            && PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _).Succeeded)
        {
            dpi = dpiX;
        }

        list.Add(new MonitorInfo(
            Rect.FromEdges(info.rcMonitor.left, info.rcMonitor.top, info.rcMonitor.right, info.rcMonitor.bottom),
            Rect.FromEdges(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom),
            dpi,
            (info.dwFlags & MonitorInfoPrimary) != 0));
        return true;
    }
}
