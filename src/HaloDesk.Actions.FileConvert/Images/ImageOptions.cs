using HaloDesk.Core.Presets;
using ImageMagick;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>What a conversion changes besides the format: the plain format conversions use only <see cref="Quality"/>; presets use the rest.</summary>
/// <param name="Quality">Quality (1–100) for JPG, WEBP, AVIF and JXL.</param>
/// <param name="MaxWidth">Largest width; bigger images shrink to fit.</param>
/// <param name="MaxHeight">Largest height; bigger images shrink to fit.</param>
/// <param name="Dpi">Resolution written into the file.</param>
/// <param name="Grayscale">Convert to grayscale.</param>
/// <param name="StripMetadata">Remove EXIF, GPS, XMP and comments (the color profile stays).</param>
/// <param name="Background">Fill for transparent areas.</param>
public sealed record ImageOptions(
    uint Quality,
    uint? MaxWidth = null,
    uint? MaxHeight = null,
    double? Dpi = null,
    bool Grayscale = false,
    bool StripMetadata = false,
    MagickColor? Background = null)
{
    /// <summary>Gets a value indicating whether a size limit is set.</summary>
    public bool Resizes => MaxWidth is not null || MaxHeight is not null;

    /// <summary>Builds the options for a preset.</summary>
    /// <param name="preset">Preset (validated when presets.json was loaded).</param>
    /// <param name="defaultQuality">Quality when the preset sets none (<c>jpegQuality</c> from settings).</param>
    /// <returns>The options.</returns>
    public static ImageOptions From(ConversionPreset preset, int defaultQuality)
    {
        ArgumentNullException.ThrowIfNull(preset);
        return new ImageOptions(
            (uint)Math.Clamp(preset.Quality ?? defaultQuality, 1, 100),
            preset.MaxWidth is { } w ? (uint)w : null,
            preset.MaxHeight is { } h ? (uint)h : null,
            preset.Dpi,
            preset.Grayscale,
            preset.StripMetadata,
            string.IsNullOrWhiteSpace(preset.Background) ? null : new MagickColor(preset.Background.Trim()));
    }
}
