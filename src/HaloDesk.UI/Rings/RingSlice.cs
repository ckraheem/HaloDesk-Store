using System.Windows.Media;

namespace HaloDesk.UI.Rings;

/// <summary>What <see cref="HaloRing"/> draws for one slot.</summary>
/// <param name="Index">1-based slot number (the keyboard shortcut; not drawn).</param>
/// <param name="Title">Main label.</param>
/// <param name="Icon">Segoe Fluent Icons glyph.</param>
/// <param name="Subtitle">Optional second line (e.g. <c>70%</c>).</param>
/// <param name="Hint">What the center says while this slice is aimed at (e.g. <c>Press 3</c>).</param>
/// <param name="IsEnabled">False draws it faded and it cannot be picked.</param>
/// <param name="IsSubmenu">True opens a nested ring (resting on it opens it too).</param>
/// <param name="IsActive">True marks it as the current mode (the editor's active tool).</param>
public sealed record RingSlice(
    int Index,
    string Title,
    string Icon,
    string? Subtitle = null,
    string? Hint = null,
    bool IsEnabled = true,
    bool IsSubmenu = false,
    bool IsActive = false);

/// <summary>The four colors <see cref="HaloRing"/> is drawn with.</summary>
/// <param name="Surface">Slice and center fill.</param>
/// <param name="Border">Outlines and the orbit.</param>
/// <param name="Text">Labels.</param>
/// <param name="Accent">The aimed-at slice, the orbit dot and the arcs.</param>
public sealed record RingColors(Color Surface, Color Border, Color Text, Color Accent)
{
    /// <summary>Gets the light theme.</summary>
    public static RingColors Light { get; } = new(Rgb(0xF9F9F9), Rgb(0xD0D0D0), Rgb(0x1B1B1B), Rgb(0x0067C0));

    /// <summary>Gets the dark theme.</summary>
    public static RingColors Dark { get; } = new(Rgb(0x2B2B2B), Rgb(0x454545), Rgb(0xF3F3F3), Rgb(0x4CC2FF));

    /// <summary>Gets a value indicating whether the surface is light (decides the label color on the accent).</summary>
    public bool IsLight => (Surface.R + Surface.G + Surface.B) / 3 > 128;

    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
