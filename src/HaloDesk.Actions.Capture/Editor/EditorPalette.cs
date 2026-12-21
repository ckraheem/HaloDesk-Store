using System.Windows.Media;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>
/// Light and dark brushes for the capture windows. Same colors as the shell's theme palette (which lives in the App project
/// that actions may not reference).
/// </summary>
internal sealed class EditorPalette
{
    private EditorPalette(string surface, string surfaceAlt, string border, string text, string hover, string accent)
    {
        Surface = Freeze(surface);
        SurfaceAlt = Freeze(surfaceAlt);
        Border = Freeze(border);
        Text = Freeze(text);
        Hover = Freeze(hover);
        Accent = Freeze(accent);
    }

    public static EditorPalette Light { get; } = new("#F9F9F9", "#EDEDED", "#D0D0D0", "#1B1B1B", "#E3E3E3", "#0067C0");

    public static EditorPalette Dark { get; } = new("#2B2B2B", "#202020", "#454545", "#F3F3F3", "#3A3A3A", "#4CC2FF");

    /// <summary>Gets a value indicating whether these are the dark colors.</summary>
    public bool IsDark => ReferenceEquals(this, Dark);

    public Brush Surface { get; }

    public Brush SurfaceAlt { get; }

    public Brush Border { get; }

    public Brush Text { get; }

    public Brush Hover { get; }

    public Brush Accent { get; }

    /// <summary>Gets the same colors for the tool ring.</summary>
    public HaloDesk.UI.Rings.RingColors RingColors => new(
        ((SolidColorBrush)Surface).Color,
        ((SolidColorBrush)Border).Color,
        ((SolidColorBrush)Text).Color,
        ((SolidColorBrush)Accent).Color);

    /// <summary>Resolves the palette for the <c>theme</c> setting.</summary>
    /// <param name="theme"><c>System</c>, <c>Light</c> or <c>Dark</c>.</param>
    /// <param name="systemIsLight">Whether Windows apps use the light theme.</param>
    /// <returns>The palette.</returns>
    public static EditorPalette Resolve(string? theme, bool systemIsLight) => theme?.ToUpperInvariant() switch
    {
        "LIGHT" => Light,
        "DARK" => Dark,
        _ => systemIsLight ? Light : Dark,
    };

    private static SolidColorBrush Freeze(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
