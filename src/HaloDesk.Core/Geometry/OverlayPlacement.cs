namespace HaloDesk.Core.Geometry;

/// <summary>Computes where the overlay window goes so the ring is centered on the cursor but stays on one monitor.</summary>
public static class OverlayPlacement
{
    /// <summary>
    /// Centers a box of <paramref name="width"/> × <paramref name="height"/> pixels on <paramref name="cursor"/>,
    /// then shifts it so it lies fully inside <paramref name="workArea"/>. If the box is larger than the work area
    /// it is aligned to the work area's top-left corner.
    /// </summary>
    /// <param name="cursor">Cursor position in physical pixels.</param>
    /// <param name="width">Box width in physical pixels.</param>
    /// <param name="height">Box height in physical pixels.</param>
    /// <param name="workArea">Work area of the monitor under the cursor, in physical pixels.</param>
    /// <returns>The window rectangle in physical pixels.</returns>
    public static Rect CenterOnCursor(Point cursor, int width, int height, Rect workArea)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);

        var left = Clamp(cursor.X - (width / 2), workArea.Left, workArea.Right - width);
        var top = Clamp(cursor.Y - (height / 2), workArea.Top, workArea.Bottom - height);
        return new Rect(left, top, width, height);
    }

    /// <summary>Converts a size in device-independent pixels (1/96 inch) to physical pixels for the given DPI.</summary>
    /// <param name="dips">Size in DIPs.</param>
    /// <param name="dpi">Monitor DPI (96 = 100 %). Zero is treated as 96.</param>
    /// <returns>Size in physical pixels, rounded up.</returns>
    public static int DipsToPixels(double dips, uint dpi) => (int)Math.Ceiling(dips * (dpi == 0 ? 96 : dpi) / 96.0);

    private static int Clamp(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);
}
