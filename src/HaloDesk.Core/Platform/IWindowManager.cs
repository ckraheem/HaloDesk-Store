using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Platform;

/// <summary>Moves, sizes and styles other apps' top-level windows (Window Commander). Rectangles are visible bounds in physical pixels.</summary>
public interface IWindowManager
{
    /// <summary>Gets a window's state, or <see langword="null"/> if it cannot be managed (gone, hidden, the Desktop or the taskbar).</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns>The state.</returns>
    ManagedWindow? GetWindow(nint hwnd);

    /// <summary>
    /// Restores the window if it is maximized or minimized and moves it so its visible frame (without the invisible resize border)
    /// is <paramref name="bounds"/>.
    /// </summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="bounds">Visible bounds.</param>
    /// <param name="maximizeAfter">Maximize again afterwards (on the monitor it now is on).</param>
    /// <returns>The outcome.</returns>
    WindowOpResult SetBounds(nint hwnd, Rect bounds, bool maximizeAfter = false);

    /// <summary>Turns always-on-top on or off.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="topmost">The new state.</param>
    /// <returns>The outcome.</returns>
    WindowOpResult SetTopmost(nint hwnd, bool topmost);

    /// <summary>Maximizes the window, or restores it if it is maximized.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns>The outcome.</returns>
    WindowOpResult ToggleMaximize(nint hwnd);

    /// <summary>Minimizes every other app window on the taskbar, without changing which window has focus.</summary>
    /// <param name="hwnd">The window to keep.</param>
    /// <returns>How many windows were minimized.</returns>
    int MinimizeAllExcept(nint hwnd);
}

/// <summary>A window's position and style.</summary>
/// <param name="Hwnd">Handle.</param>
/// <param name="Bounds">Visible bounds.</param>
/// <param name="WorkArea">Work area of the monitor showing most of it.</param>
/// <param name="IsMaximized">Whether it is maximized.</param>
/// <param name="IsTopmost">Whether it is always on top.</param>
public sealed record ManagedWindow(nint Hwnd, Rect Bounds, Rect WorkArea, bool IsMaximized, bool IsTopmost);

/// <summary>Outcome of a window operation.</summary>
public enum WindowOpResult
{
    /// <summary>Done.</summary>
    Ok,

    /// <summary>The window is gone.</summary>
    NotFound,

    /// <summary>The window belongs to an app running as administrator (Windows blocks changes from a normal app).</summary>
    AccessDenied,

    /// <summary>Windows refused for another reason.</summary>
    Failed,
}
