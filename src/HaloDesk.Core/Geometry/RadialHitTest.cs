namespace HaloDesk.Core.Geometry;

/// <summary>Which slice of a ring a point is in. Slice 0 is centered at 12 o'clock and the rest follow clockwise, as on screen.</summary>
public static class RadialHitTest
{
    /// <summary>Gets the slice in the direction of (<paramref name="dx"/>, <paramref name="dy"/>) from the ring's center.</summary>
    /// <param name="dx">Horizontal offset from the center (right is positive).</param>
    /// <param name="dy">Vertical offset from the center (down is positive, as on screen).</param>
    /// <param name="sliceCount">Number of slices.</param>
    /// <param name="deadZone">Distance from the center within which no slice is picked.</param>
    /// <returns>The 0-based slice, or <see langword="null"/> inside the dead zone or without slices.</returns>
    public static int? SliceAt(double dx, double dy, int sliceCount, double deadZone)
    {
        if (sliceCount <= 0 || Math.Sqrt((dx * dx) + (dy * dy)) <= deadZone)
        {
            return null;
        }

        // 0° at 12 o'clock, increasing clockwise.
        var angle = Math.Atan2(dx, -dy) * 180 / Math.PI;
        if (angle < 0)
        {
            angle += 360;
        }

        var span = 360.0 / sliceCount;
        return (int)Math.Floor((angle + (span / 2)) / span) % sliceCount;
    }
}
