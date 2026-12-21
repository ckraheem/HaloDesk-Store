namespace HaloDesk.Core.Geometry;

/// <summary>A point in physical screen pixels (virtual-screen coordinates).</summary>
/// <param name="X">Horizontal position in pixels.</param>
/// <param name="Y">Vertical position in pixels.</param>
public readonly record struct Point(int X, int Y);
