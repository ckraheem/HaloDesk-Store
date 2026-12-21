using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Platform;

/// <summary>Native window helpers for windows that action plugins create (they may not use P/Invoke themselves).</summary>
public interface IWindowService
{
    /// <summary>Keeps the window out of the taskbar and Alt+Tab.</summary>
    /// <param name="hwnd">Window handle.</param>
    void MakeToolWindow(nint hwnd);

    /// <summary>Moves and sizes a window in physical pixels, without activating it.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="bounds">Bounds in physical pixels.</param>
    /// <param name="topmost">Whether to keep it above other windows.</param>
    void SetBounds(nint hwnd, Rect bounds, bool topmost);

    /// <summary>Brings one of HaloDesk's own windows to the foreground, working around the foreground lock.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns><see langword="true"/> if it is now the foreground window.</returns>
    bool BringToForeground(nint hwnd);

    /// <summary>Gives a window a dark or light title bar, to match its content.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <param name="dark">Whether the title bar is dark.</param>
    void SetDarkTitleBar(nint hwnd, bool dark);

    /// <summary>Gets a value indicating whether Windows apps use the light theme.</summary>
    /// <returns><see langword="true"/> for light.</returns>
    bool AppsUseLightTheme();
}
