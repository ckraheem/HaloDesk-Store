using HaloDesk.Core.Geometry;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Captures the foreground window and monitor context.</summary>
public interface IForegroundCapture
{
    /// <summary>Captures the foreground window, cursor and monitor.</summary>
    /// <returns>The snapshot.</returns>
    ForegroundSnapshot Capture();

    /// <summary>Gets the cursor position in physical pixels.</summary>
    /// <returns>The cursor position.</returns>
    Point GetCursorPosition();

    /// <summary>Gets the work area and DPI of the monitor nearest to <paramref name="point"/>.</summary>
    /// <param name="point">A point in physical pixels.</param>
    /// <returns>The work area in physical pixels and the effective DPI.</returns>
    (Rect WorkArea, uint Dpi) GetMonitor(Point point);
}
