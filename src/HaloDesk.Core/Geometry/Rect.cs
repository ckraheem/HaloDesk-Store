namespace HaloDesk.Core.Geometry;

/// <summary>A rectangle in physical screen pixels (virtual-screen coordinates).</summary>
/// <param name="Left">Left edge in pixels.</param>
/// <param name="Top">Top edge in pixels.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public readonly record struct Rect(int Left, int Top, int Width, int Height)
{
    /// <summary>Gets the exclusive right edge.</summary>
    public int Right => Left + Width;

    /// <summary>Gets the exclusive bottom edge.</summary>
    public int Bottom => Top + Height;

    /// <summary>Gets a value indicating whether the rectangle covers no pixels.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Gets an empty rectangle at the origin.</summary>
    public static Rect Empty => default;

    /// <summary>Creates a rectangle from its edges.</summary>
    /// <param name="left">Left edge.</param>
    /// <param name="top">Top edge.</param>
    /// <param name="right">Exclusive right edge.</param>
    /// <param name="bottom">Exclusive bottom edge.</param>
    /// <returns>The rectangle.</returns>
    public static Rect FromEdges(int left, int top, int right, int bottom) => new(left, top, right - left, bottom - top);

    /// <summary>
    /// Creates the rectangle a drag from <paramref name="a"/> to <paramref name="b"/> selects, in any direction.
    /// Both corner pixels are inside it, so a click without movement selects one pixel.
    /// </summary>
    /// <param name="a">Where the drag started.</param>
    /// <param name="b">Where the pointer is now.</param>
    /// <returns>The normalized rectangle.</returns>
    public static Rect FromCorners(Point a, Point b) =>
        FromEdges(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);

    /// <summary>Gets a value indicating whether <paramref name="point"/> lies inside the rectangle.</summary>
    /// <param name="point">Point in the same coordinates.</param>
    /// <returns><see langword="true"/> if inside (right and bottom edges are exclusive).</returns>
    public bool Contains(Point point) => point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;

    /// <summary>Gets the overlap of two rectangles.</summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The overlap, or <see cref="Empty"/> if they do not overlap.</returns>
    public Rect Intersect(Rect other)
    {
        var left = Math.Max(Left, other.Left);
        var top = Math.Max(Top, other.Top);
        var right = Math.Min(Right, other.Right);
        var bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top ? FromEdges(left, top, right, bottom) : Empty;
    }

    /// <summary>Gets the smallest rectangle that contains both. An empty rectangle is ignored.</summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The bounding rectangle.</returns>
    public Rect Union(Rect other)
    {
        if (IsEmpty)
        {
            return other;
        }

        return other.IsEmpty
            ? this
            : FromEdges(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
    }

    /// <summary>Moves the rectangle.</summary>
    /// <param name="dx">Horizontal offset.</param>
    /// <param name="dy">Vertical offset.</param>
    /// <returns>The moved rectangle.</returns>
    public Rect Offset(int dx, int dy) => this with { Left = Left + dx, Top = Top + dy };
}
