using HaloDesk.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Window-style and placement helpers for HaloDesk's own windows.</summary>
public static class WindowInterop
{
    /// <summary>
    /// Adds <c>WS_EX_TOOLWINDOW</c> so the window never appears in the taskbar or Alt+Tab.
    /// Optionally adds <c>WS_EX_NOACTIVATE</c> for windows that must never take focus (toasts).
    /// </summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="noActivate">Whether to add <c>WS_EX_NOACTIVATE</c>.</param>
    public static void MakeToolWindow(nint hwnd, bool noActivate = false)
    {
        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style |= WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
        style &= ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
        if (noActivate)
        {
            style |= WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
        }

        _ = PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)style);
    }

    /// <summary>Moves and sizes a window in physical pixels and keeps it topmost, without activating it.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="bounds">Bounds in physical pixels.</param>
    /// <returns><see langword="true"/> on success.</returns>
    public static bool SetBounds(nint hwnd, Rect bounds) =>
        PInvoke.SetWindowPos(
            (HWND)hwnd,
            HWND.HWND_TOPMOST,
            bounds.Left,
            bounds.Top,
            bounds.Width,
            bounds.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);

    /// <summary>Moves and sizes an ordinary window in physical pixels without changing its z-order or activating it.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="bounds">Bounds in physical pixels.</param>
    /// <returns><see langword="true"/> on success.</returns>
    public static bool Move(nint hwnd, Rect bounds) =>
        PInvoke.SetWindowPos(
            (HWND)hwnd,
            HWND.Null,
            bounds.Left,
            bounds.Top,
            bounds.Width,
            bounds.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);

    /// <summary>Gives a window a dark or light title bar. Does nothing on Windows versions without dark title bars.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="dark">Whether the title bar is dark.</param>
    public static unsafe void SetDarkTitleBar(nint hwnd, bool dark)
    {
        var value = dark ? 1 : 0;
        _ = PInvoke.DwmSetWindowAttribute((HWND)hwnd, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, &value, sizeof(int));
    }

    /// <summary>Gets the DPI the window is currently rendered at (96 = 100 %).</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns>The DPI, or 96 on systems without per-window DPI.</returns>
    public static uint GetDpi(nint hwnd) =>
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393) ? PInvoke.GetDpiForWindow((HWND)hwnd) : 96u;

    /// <summary>Gets the current foreground window.</summary>
    /// <returns>The window handle.</returns>
    public static nint GetForegroundWindow() => PInvoke.GetForegroundWindow();
}
