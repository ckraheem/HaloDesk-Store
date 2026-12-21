using System.Globalization;
using System.Text.Json.Serialization;

namespace HaloDesk.Core.Presets;

/// <summary>
/// A named set of image conversion settings from <c>presets.json</c>, used by slices (<c>"preset": "Web JPG"</c>) and watch
/// folders. Only <see cref="Name"/> and <see cref="Format"/> are required; everything else keeps the image as it is.
/// </summary>
public sealed record ConversionPreset
{
    /// <summary>Gets the name slices and watch folders refer to, e.g. <c>Web JPG</c>. Unique, any case.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the output format: one of <see cref="PresetFormats.All"/>.</summary>
    public string Format { get; init; } = "png";

    /// <summary>Gets the quality (1–100) for JPG, WEBP, AVIF and JXL; <see langword="null"/> uses <c>jpegQuality</c> from settings.</summary>
    public int? Quality { get; init; }

    /// <summary>Gets the largest width in pixels; bigger images shrink to fit (never enlarged). <see langword="null"/> for no limit.</summary>
    public int? MaxWidth { get; init; }

    /// <summary>Gets the largest height in pixels; bigger images shrink to fit (never enlarged). <see langword="null"/> for no limit.</summary>
    public int? MaxHeight { get; init; }

    /// <summary>Gets the resolution written into the file (pixels per inch), e.g. 300 for print. <see langword="null"/> keeps it.</summary>
    public int? Dpi { get; init; }

    /// <summary>Gets a value indicating whether the output is grayscale.</summary>
    public bool Grayscale { get; init; }

    /// <summary>Gets a value indicating whether EXIF, GPS, XMP and comments are removed (the color profile is kept).</summary>
    public bool StripMetadata { get; init; }

    /// <summary>Gets the color transparent areas are filled with, <c>#RRGGBB</c>; <see langword="null"/> keeps transparency (white for JPG).</summary>
    public string? Background { get; init; }

    /// <summary>
    /// Gets where outputs go: <see langword="null"/> next to the source, a folder name such as <c>converted</c> (made next to the
    /// source), or a full path (environment variables work).
    /// </summary>
    public string? OutputFolder { get; init; }

    /// <summary>Gets the output file name without extension; see <see cref="PresetNaming"/> for the tokens. Default <c>{name} ({preset})</c>.</summary>
    public string? FileName { get; init; }

    /// <summary>Gets a short description for a ring slice, e.g. <c>JPG 80% ≤1920</c>.</summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            var parts = new List<string> { PresetFormats.Display(Format) };
            if (Quality is { } q && PresetFormats.UsesQuality(Format))
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{q}%"));
            }

            if (MaxWidth is { } w && MaxHeight is { } h)
            {
                parts.Add(w == h ? string.Create(CultureInfo.InvariantCulture, $"≤{w}") : string.Create(CultureInfo.InvariantCulture, $"≤{w}×{h}"));
            }
            else if ((MaxWidth ?? MaxHeight) is { } edge)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"≤{edge}"));
            }

            if (Dpi is { } dpi)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{dpi} dpi"));
            }

            if (Grayscale)
            {
                parts.Add("gray");
            }

            return string.Join(' ', parts);
        }
    }
}

/// <summary>A folder whose new files are converted with a preset (<c>"watchFolders"</c> in <c>presets.json</c>).</summary>
public sealed record WatchFolder
{
    /// <summary>Gets the watched folder (full path; environment variables work). Only files directly in it are converted.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>Gets the name of the preset to apply.</summary>
    public string Preset { get; init; } = string.Empty;

    /// <summary>
    /// Gets the subfolder (a plain folder name, made inside <see cref="Folder"/>) the original is moved into after a successful
    /// conversion; <see langword="null"/> leaves it where it is.
    /// </summary>
    public string? MoveOriginalsTo { get; init; }

    /// <summary>Gets a value indicating whether this folder is skipped for now.</summary>
    public bool Paused { get; init; }
}

/// <summary>The contents of <c>presets.json</c>.</summary>
public sealed record PresetsDocument
{
    /// <summary>Gets the presets, in the order shown in Settings and in the Presets slice.</summary>
    public IReadOnlyList<ConversionPreset> Presets { get; init; } = [];

    /// <summary>Gets the watch folders.</summary>
    public IReadOnlyList<WatchFolder> WatchFolders { get; init; } = [];

    /// <summary>Finds a preset by name, ignoring case.</summary>
    /// <param name="name">Preset name.</param>
    /// <returns>The preset, or <see langword="null"/>.</returns>
    public ConversionPreset? Find(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : Presets.FirstOrDefault(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>The output formats a preset can name.</summary>
public static class PresetFormats
{
    /// <summary>Every accepted <c>format</c> value (lower case; <c>jpeg</c> and <c>tif</c> are accepted as aliases).</summary>
    public static readonly IReadOnlyList<string> All = ["png", "jpg", "webp", "avif", "jxl", "gif", "bmp", "tiff", "ico", "pdf"];

    /// <summary>Normalizes a format name (<c>JPEG</c> → <c>jpg</c>), or returns <see langword="null"/> when it is unknown.</summary>
    /// <param name="format">Format as written.</param>
    /// <returns>The canonical name.</returns>
    public static string? Normalize(string? format)
    {
        var f = format?.Trim().TrimStart('.').ToLowerInvariant();
        f = f switch
        {
            "jpeg" => "jpg",
            "tif" => "tiff",
            _ => f,
        };
        return f is not null && All.Contains(f) ? f : null;
    }

    /// <summary>Gets whether the format has a quality setting.</summary>
    /// <param name="format">Format.</param>
    /// <returns><see langword="true"/> for JPG, WEBP, AVIF and JXL.</returns>
    public static bool UsesQuality(string? format) => Normalize(format) is "jpg" or "webp" or "avif" or "jxl";

    /// <summary>Gets the upper-case name shown to people, e.g. <c>JPG</c>.</summary>
    /// <param name="format">Format.</param>
    /// <returns>The display name.</returns>
    public static string Display(string? format) => (Normalize(format) ?? format ?? string.Empty).ToUpperInvariant();
}
