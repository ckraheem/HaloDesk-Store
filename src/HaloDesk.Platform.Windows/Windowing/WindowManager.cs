using System.Runtime.InteropServices;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>
/// Win32 implementation of the Window Commander. Works on Win32, WPF and UWP/WinUI windows (UWP apps are hosted in an
/// <c>ApplicationFrameWindow</c>, which is the foreground window and accepts the same calls). Windows of apps running as
/// administrator reject changes from a normal-integrity process (UIPI); those calls report <see cref="WindowOpResult.AccessDenied"/>.
/// </summary>
public sealed partial class WindowManager : IWindowManager
{
    private const int ErrorAccessDenied = 5;

    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
    };

    // Windows we made layered for opacity, so returning to 100 % removes the style again (and leaves apps that are layered on their own alone).
    private readonly ILogger<WindowManager> _logger;

    /// <summary>Initializes a new instance of the <see cref="WindowManager"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public WindowManager(ILogger<WindowManager> logger) => _logger = logger;

    /// <inheritdoc />
    public ManagedWindow? GetWindow(nint hwnd)
    {
        var window = (HWND)hwnd;
        if (!IsManageable(window))
        {
            return null;
        }

        var monitor = PInvoke.MonitorFromWindow(window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var exStyle = ExStyle(window);
        return new ManagedWindow(
            hwnd,
            VisibleBounds(window),
            Rect.FromEdges(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom),
            PInvoke.IsZoomed(window),
            exStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_TOPMOST));
    }

    /// <inheritdoc />
    public WindowOpResult SetBounds(nint hwnd, Rect bounds, bool maximizeAfter = false)
    {
        var window = (HWND)hwnd;
        if (!PInvoke.IsWindow(window))
        {
            return WindowOpResult.NotFound;
        }

        if (PInvoke.IsZoomed(window) || PInvoke.IsIconic(window))
        {
            PInvoke.ShowWindow(window, SHOW_WINDOW_CMD.SW_RESTORE);
        }

        // Moving to a monitor with another DPI makes per-monitor-aware apps rescale themselves, and the invisible border
        // changes with the DPI, so a second pass puts the visible frame exactly where it belongs.
        for (var pass = 0; pass < 2; pass++)
        {
            var result = Move(window, Expand(bounds, Borders(window)));
            if (result != WindowOpResult.Ok)
            {
                return result;
            }

            if (VisibleBounds(window) == bounds)
            {
                break;
            }
        }

        if (maximizeAfter)
        {
            PInvoke.ShowWindow(window, SHOW_WINDOW_CMD.SW_MAXIMIZE);
        }

        return WindowOpResult.Ok;
    }

    /// <inheritdoc />
    public WindowOpResult SetTopmost(nint hwnd, bool topmost)
    {
        var window = (HWND)hwnd;
        if (!PInvoke.IsWindow(window))
        {
            return WindowOpResult.NotFound;
        }

        var ok = PInvoke.SetWindowPos(
            window,
            topmost ? HWND.HWND_TOPMOST : HWND.HWND_NOTOPMOST,
            0,
            0,
            0,
            0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        if (!ok)
        {
            return Failure("SetWindowPos (topmost)");
        }

        // UIPI can drop the change silently; check that it took.
        return ExStyle(window).HasFlag(WINDOW_EX_STYLE.WS_EX_TOPMOST) == topmost ? WindowOpResult.Ok : WindowOpResult.AccessDenied;
    }

    /// <inheritdoc />
    public WindowOpResult ToggleMaximize(nint hwnd)
    {
        var window = (HWND)hwnd;
        if (!PInvoke.IsWindow(window))
        {
            return WindowOpResult.NotFound;
        }

        var maximize = !PInvoke.IsZoomed(window);
        PInvoke.ShowWindow(window, maximize ? SHOW_WINDOW_CMD.SW_MAXIMIZE : SHOW_WINDOW_CMD.SW_RESTORE);

        // UIPI ignores the request for an elevated window; check that it took.
        return PInvoke.IsZoomed(window) == maximize ? WindowOpResult.Ok : WindowOpResult.AccessDenied;
    }

    /// <inheritdoc />
    public int MinimizeAllExcept(nint hwnd)
    {
        var keep = (HWND)hwnd;
        var candidates = new List<HWND>();
        var handle = GCHandle.Alloc(candidates);
        try
        {
            PInvoke.EnumWindows(EnumCallback, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        var count = 0;
        foreach (var window in candidates)
        {
            if (window == keep || IsOwnedBy(keep, window) || !IsTaskbarWindow(window))
            {
                continue;
            }

            // Async so a hung app cannot block us; "no activate" keeps focus on the window the user is in.
            if (PInvoke.ShowWindowAsync(window, SHOW_WINDOW_CMD.SW_SHOWMINNOACTIVE))
            {
                count++;
            }
        }

        LogMinimized(_logger, count);
        return count;
    }

    private static readonly unsafe WNDENUMPROC EnumCallback = (window, data) =>
    {
        ((List<HWND>)GCHandle.FromIntPtr(data).Target!).Add(window);
        return true;
    };

    private static unsafe bool IsManageable(HWND window)
    {
        if (window.IsNull || !PInvoke.IsWindow(window) || !PInvoke.IsWindowVisible(window) || window == PInvoke.GetShellWindow())
        {
            return false;
        }

        Span<char> buffer = stackalloc char[64];
        fixed (char* p = buffer)
        {
            var length = PInvoke.GetClassName(window, p, buffer.Length);
            return !ShellClasses.Contains(new string(p, 0, Math.Max(0, length)));
        }
    }

    /// <summary>The windows Alt+Tab and the taskbar show: visible, not minimized, not cloaked, unowned or app windows, not tool windows.</summary>
    private static bool IsTaskbarWindow(HWND window) => !PInvoke.IsIconic(window) && IsOnTaskbar(window);

    /// <summary>Gets whether a window, minimized or not, is one the taskbar shows rather than an app's hidden helper.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns><see langword="true"/> for a window people can switch to.</returns>
    public static unsafe bool IsOnTaskbar(nint hwnd)
    {
        var window = (HWND)hwnd;
        if (!IsManageable(window))
        {
            return false;
        }

        var exStyle = ExStyle(window);
        if (exStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) || exStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_NOACTIVATE))
        {
            return false;
        }

        var style = (WINDOW_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        if (!style.HasFlag(WINDOW_STYLE.WS_MINIMIZEBOX))
        {
            return false; // Dialogs and splash screens.
        }

        var owned = !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull;
        if (owned && !exStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_APPWINDOW))
        {
            return false;
        }

        // Suspended UWP apps and windows on other virtual desktops are "cloaked": present but invisible.
        int cloaked;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(int)).Failed || cloaked == 0;
    }

    private static bool IsOwnedBy(HWND owner, HWND window)
    {
        for (var w = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_OWNER))
        {
            if (w == owner)
            {
                return true;
            }
        }

        // Also keep the owner of the window we keep (a dialog's main window).
        for (var w = PInvoke.GetWindow(owner, GET_WINDOW_CMD.GW_OWNER); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_OWNER))
        {
            if (w == window)
            {
                return true;
            }
        }

        return false;
    }

    private static WINDOW_EX_STYLE ExStyle(HWND window) => (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

    private static WindowOpResult SetExStyle(HWND window, WINDOW_EX_STYLE style)
    {
        // SetWindowLong returns the previous value, which can legitimately be 0; clear the error first to tell them apart.
        Marshal.SetLastPInvokeError(0);
        if (PInvoke.SetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)style) == 0 && Marshal.GetLastPInvokeError() != 0)
        {
            return Marshal.GetLastPInvokeError() == ErrorAccessDenied ? WindowOpResult.AccessDenied : WindowOpResult.Failed;
        }

        return ExStyle(window) == style ? WindowOpResult.Ok : WindowOpResult.AccessDenied;
    }

    private static Rect WindowRect(HWND window) =>
        PInvoke.GetWindowRect(window, out var r) ? Rect.FromEdges(r.left, r.top, r.right, r.bottom) : Rect.Empty;

    /// <summary>The frame the user sees: DWM's extended frame bounds, which exclude the invisible resize border.</summary>
    private static unsafe Rect VisibleBounds(HWND window)
    {
        RECT frame;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &frame, (uint)sizeof(RECT)).Succeeded
            ? Rect.FromEdges(frame.left, frame.top, frame.right, frame.bottom)
            : WindowRect(window);
    }

    /// <summary>The invisible border on each side (window rectangle minus visible frame).</summary>
    private static (int Left, int Top, int Right, int Bottom) Borders(HWND window)
    {
        var outer = WindowRect(window);
        var visible = VisibleBounds(window);
        if (outer.IsEmpty || visible.IsEmpty)
        {
            return default;
        }

        return (Math.Max(0, visible.Left - outer.Left), Math.Max(0, visible.Top - outer.Top), Math.Max(0, outer.Right - visible.Right), Math.Max(0, outer.Bottom - visible.Bottom));
    }

    private static Rect Expand(Rect r, (int Left, int Top, int Right, int Bottom) b) =>
        Rect.FromEdges(r.Left - b.Left, r.Top - b.Top, r.Right + b.Right, r.Bottom + b.Bottom);

    private static WindowOpResult Move(HWND window, Rect outer)
    {
        Marshal.SetLastPInvokeError(0);
        var ok = PInvoke.SetWindowPos(
            window,
            HWND.Null,
            outer.Left,
            outer.Top,
            outer.Width,
            outer.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);
        if (ok)
        {
            return WindowOpResult.Ok;
        }

        return Marshal.GetLastPInvokeError() == ErrorAccessDenied ? WindowOpResult.AccessDenied : WindowOpResult.Failed;
    }

    private WindowOpResult Failure(string call)
    {
        var error = Marshal.GetLastPInvokeError();
        LogCallFailed(_logger, call, error);
        return error == ErrorAccessDenied ? WindowOpResult.AccessDenied : WindowOpResult.Failed;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Minimized {Count} window(s)")]
    private static partial void LogMinimized(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Call} failed with Win32 error {Error}")]
    private static partial void LogCallFailed(ILogger logger, string call, int error);
}
