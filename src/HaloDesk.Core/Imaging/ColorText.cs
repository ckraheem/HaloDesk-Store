using System.Globalization;

namespace HaloDesk.Core.Imaging;

/// <summary>Writes a picked screen color as text: <c>#1E90FF</c>, <c>rgb(30, 144, 255)</c> or <c>hsl(210, 100%, 56%)</c>.</summary>
public static class ColorText
{
    /// <summary>Formats a color.</summary>
    /// <param name="argb">Packed 0xAARRGGBB (alpha is ignored: screen pixels are opaque).</param>
    /// <param name="format"><c>hex</c> (default), <c>rgb</c> or <c>hsl</c>.</param>
    /// <returns>The text.</returns>
    public static string Format(uint argb, string? format)
    {
        var (r, g, b) = ((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        switch (format?.ToUpperInvariant())
        {
            case "RGB":
                return string.Create(CultureInfo.InvariantCulture, $"rgb({r}, {g}, {b})");
            case "HSL":
                var (h, s, l) = ToHsl(r, g, b);
                return string.Create(CultureInfo.InvariantCulture, $"hsl({h}, {s}%, {l}%)");
            default:
                return string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");
        }
    }

    /// <summary>Converts RGB to hue (0–359), saturation and lightness (0–100), rounded.</summary>
    /// <param name="r">Red.</param>
    /// <param name="g">Green.</param>
    /// <param name="b">Blue.</param>
    /// <returns>Hue, saturation and lightness.</returns>
    public static (int H, int S, int L) ToHsl(byte r, byte g, byte b)
    {
        double rf = r / 255d, gf = g / 255d, bf = b / 255d;
        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var l = (max + min) / 2;
        var d = max - min;
        if (d == 0)
        {
            return (0, 0, (int)Math.Round(l * 100, MidpointRounding.AwayFromZero));
        }

        var s = d / (1 - Math.Abs((2 * l) - 1));
        double h = max == rf ? ((gf - bf) / d) % 6 : max == gf ? ((bf - rf) / d) + 2 : ((rf - gf) / d) + 4;
        h *= 60;
        if (h < 0)
        {
            h += 360;
        }

        return ((int)Math.Round(h, MidpointRounding.AwayFromZero) % 360, (int)Math.Round(s * 100, MidpointRounding.AwayFromZero), (int)Math.Round(l * 100, MidpointRounding.AwayFromZero));
    }
}
