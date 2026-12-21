using System.Windows.Media;
using HaloDesk.Core.Config;
using HaloDesk.Platform.Windows.Theming;

namespace HaloDesk.App.Theming;

/// <summary>Light and dark brushes for HaloDesk's own surfaces. Follows the Windows app theme unless overridden in settings.</summary>
internal sealed class ThemePalette
{
    private ThemePalette(bool isLight, string surface, string surfaceAlt, string border, string text, string hover, string accent)
    {
        IsLight = isLight;
        Surface = Freeze(surface);
        SurfaceAlt = Freeze(surfaceAlt);
        Border = Freeze(border);
        Text = Freeze(text);
        Hover = Freeze(hover);
        Accent = Freeze(accent);
    }

    public static ThemePalette Light { get; } = new(true, "#F9F9F9", "#EDEDED", "#D0D0D0", "#1B1B1B", "#E3E3E3", "#0067C0");

    public static ThemePalette Dark { get; } = new(false, "#2B2B2B", "#202020", "#454545", "#F3F3F3", "#3A3A3A", "#4CC2FF");

    public bool IsLight { get; }

    public Brush Surface { get; }

    public Brush SurfaceAlt { get; }

    public Brush Border { get; }

    public Brush Text { get; }

    public Brush Hover { get; }

    public Brush Accent { get; }

    /// <summary>Gets the same colors for the ring control.</summary>
    public HaloDesk.UI.Rings.RingColors RingColors => new(
        ((SolidColorBrush)Surface).Color,
        ((SolidColorBrush)Border).Color,
        ((SolidColorBrush)Text).Color,
        ((SolidColorBrush)Accent).Color);

    /// <summary>Resolves the palette for the configured theme.</summary>
    /// <param name="settings">Settings.</param>
    /// <returns>The palette.</returns>
    public static ThemePalette Resolve(AppSettings settings) => settings.Theme?.ToUpperInvariant() switch
    {
        "LIGHT" => Light,
        "DARK" => Dark,
        _ => SystemTheme.AppsUseLightTheme() ? Light : Dark,
    };

    private static SolidColorBrush Freeze(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
