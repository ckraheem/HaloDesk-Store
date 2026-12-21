using HaloDesk.Core.Platform;

namespace HaloDesk.Core.Geometry;

/// <summary>Where <see cref="WindowLayout.Snap"/> puts a window.</summary>
public enum SnapPosition
{
    /// <summary>Left half of the work area.</summary>
    Left,

    /// <summary>Right half.</summary>
    Right,

    /// <summary>Top half.</summary>
    Top,

    /// <summary>Bottom half.</summary>
    Bottom,

    /// <summary>Centered, <see cref="WindowLayout.CenterFraction"/> of the work area.</summary>
    Center,
}

/// <summary>Pure window-placement math for the Window Commander. All rectangles are visible bounds in physical pixels.</summary>
public static class WindowLayout
{
    /// <summary>Share of the work area a centered window gets.</summary>
    public const double CenterFraction = 0.7;

    /// <summary>Parses a <c>position</c> argument.</summary>
    /// <param name="text"><c>left</c>, <c>right</c>, <c>top</c>, <c>bottom</c> or <c>center</c> (case-insensitive).</param>
    /// <param name="position">The position.</param>
    /// <returns><see langword="true"/> if recognized.</returns>
    public static bool TryParse(string? text, out SnapPosition position) =>
        Enum.TryParse(text?.Trim(), ignoreCase: true, out position) && Enum.IsDefined(position) && !int.TryParse(text, out _);

    /// <summary>Gets the bounds for <paramref name="position"/> in <paramref name="workArea"/>. Odd sizes give the extra pixel to the right/bottom half.</summary>
    /// <param name="workArea">Work area of the window's monitor.</param>
    /// <param name="position">Target.</param>
    /// <returns>The window bounds.</returns>
    public static Rect Snap(Rect workArea, SnapPosition position)
    {
        var halfWidth = workArea.Width / 2;
        var halfHeight = workArea.Height / 2;
        return position switch
        {
            SnapPosition.Left => workArea with { Width = halfWidth },
            SnapPosition.Right => new Rect(workArea.Left + halfWidth, workArea.Top, workArea.Width - halfWidth, workArea.Height),
            SnapPosition.Top => workArea with { Height = halfHeight },
            SnapPosition.Bottom => new Rect(workArea.Left, workArea.Top + halfHeight, workArea.Width, workArea.Height - halfHeight),
            _ => Centered(workArea, (int)Math.Round(workArea.Width * CenterFraction), (int)Math.Round(workArea.Height * CenterFraction)),
        };
    }

    /// <summary>
    /// Picks the monitor after the one showing most of <paramref name="window"/>, in reading order (left to right, then top to
    /// bottom), wrapping around.
    /// </summary>
    /// <param name="monitors">Monitors.</param>
    /// <param name="window">Window bounds.</param>
    /// <returns>The next monitor, or <see langword="null"/> with fewer than two monitors.</returns>
    public static MonitorInfo? NextMonitor(IReadOnlyList<MonitorInfo> monitors, Rect window)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count < 2)
        {
            return null;
        }

        var ordered = monitors.OrderBy(m => m.Bounds.Left).ThenBy(m => m.Bounds.Top).ToList();
        var current = MonitorInfo.ForRegion(ordered, window);
        return ordered[(ordered.IndexOf(current) + 1) % ordered.Count];
    }

    /// <summary>
    /// Maps <paramref name="window"/> from one work area to another, keeping its relative position and size (a window covering the
    /// left third of a 1920 px screen covers the left third of a 3840 px one). The result is clamped inside <paramref name="to"/>.
    /// </summary>
    /// <param name="window">Window bounds.</param>
    /// <param name="from">Source work area.</param>
    /// <param name="to">Target work area.</param>
    /// <returns>The new bounds.</returns>
    public static Rect MoveProportional(Rect window, Rect from, Rect to)
    {
        if (from.IsEmpty || to.IsEmpty)
        {
            return window;
        }

        var sx = (double)to.Width / from.Width;
        var sy = (double)to.Height / from.Height;
        var width = Math.Clamp((int)Math.Round(window.Width * sx), 1, to.Width);
        var height = Math.Clamp((int)Math.Round(window.Height * sy), 1, to.Height);
        var left = to.Left + (int)Math.Round((window.Left - from.Left) * sx);
        var top = to.Top + (int)Math.Round((window.Top - from.Top) * sy);
        return new Rect(Math.Clamp(left, to.Left, to.Right - width), Math.Clamp(top, to.Top, to.Bottom - height), width, height);
    }

    private static Rect Centered(Rect area, int width, int height) =>
        new(area.Left + ((area.Width - width) / 2), area.Top + ((area.Height - height) / 2), width, height);
}
