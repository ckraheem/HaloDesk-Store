using HaloDesk.Core.Geometry;
using HaloDesk.Core.Imaging;

namespace HaloDesk.Core.Platform;

/// <summary>Reads screen pixels and the monitor layout. Everything is in physical pixels (virtual-screen coordinates).</summary>
public interface IScreenCapture
{
    /// <summary>Gets every monitor, primary first.</summary>
    /// <returns>The monitors.</returns>
    IReadOnlyList<MonitorInfo> GetMonitors();

    /// <summary>Copies the pixels currently shown in <paramref name="bounds"/>. Areas outside every monitor are black.</summary>
    /// <param name="bounds">Region in physical pixels.</param>
    /// <returns>The pixels (alpha is always 255).</returns>
    PixelBuffer Capture(Rect bounds);

    /// <summary>Gets a window's visible bounds, without the invisible resize border Windows 10 and 11 add.</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns>The bounds, or <see langword="null"/> if the window is gone, minimized or hidden.</returns>
    Rect? GetWindowBounds(nint hwnd);

    /// <summary>Gets the cursor position.</summary>
    /// <returns>The position in physical pixels.</returns>
    Point GetCursorPosition();
}

/// <summary>One display.</summary>
/// <param name="Bounds">Full monitor area in physical pixels.</param>
/// <param name="WorkArea">Area without the taskbar, in physical pixels.</param>
/// <param name="Dpi">Effective DPI (96 = 100 %).</param>
/// <param name="IsPrimary">Whether this is the primary monitor.</param>
public sealed record MonitorInfo(Rect Bounds, Rect WorkArea, uint Dpi, bool IsPrimary)
{
    /// <summary>Gets the display scale (1.0 = 100 %).</summary>
    public double Scale => (Dpi == 0 ? 96 : Dpi) / 96.0;

    /// <summary>Gets the bounding rectangle of all monitors.</summary>
    /// <param name="monitors">Monitors.</param>
    /// <returns>The virtual screen.</returns>
    public static Rect VirtualScreen(IEnumerable<MonitorInfo> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        return monitors.Aggregate(Rect.Empty, (all, m) => all.Union(m.Bounds));
    }

    /// <summary>
    /// Picks the monitor that shows most of <paramref name="region"/>; ties go to the first. Falls back to the first monitor
    /// when the region is off-screen.
    /// </summary>
    /// <param name="monitors">Monitors (non-empty).</param>
    /// <param name="region">Region in physical pixels.</param>
    /// <returns>The monitor.</returns>
    public static MonitorInfo ForRegion(IReadOnlyList<MonitorInfo> monitors, Rect region)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentOutOfRangeException.ThrowIfZero(monitors.Count);
        var best = monitors[0];
        long bestArea = -1;
        foreach (var m in monitors)
        {
            var overlap = m.Bounds.Intersect(region);
            var area = (long)overlap.Width * overlap.Height;
            if (area > bestArea)
            {
                best = m;
                bestArea = area;
            }
        }

        return best;
    }
}
