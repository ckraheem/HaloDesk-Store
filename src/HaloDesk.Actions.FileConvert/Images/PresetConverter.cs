using HaloDesk.Core.Config;
using HaloDesk.Core.Files;
using HaloDesk.Core.Presets;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>
/// Converts one image with a <see cref="ConversionPreset"/>: format, size limit, DPI, grayscale, metadata and background, into
/// the preset's folder under the preset's file name. The output name is reserved atomically and never the source.
/// Used by <c>image.convert</c> with a <c>preset</c> argument and by watch folders.
/// </summary>
public sealed class PresetConverter
{
    private readonly IConfigStore _config;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="PresetConverter"/> class.</summary>
    /// <param name="config">Settings (default quality).</param>
    /// <param name="time">Clock for the <c>{date}</c> token.</param>
    public PresetConverter(IConfigStore config, TimeProvider time)
    {
        _config = config;
        _time = time;
    }

    /// <summary>Gets whether <paramref name="path"/> is an image a preset can convert.</summary>
    /// <param name="path">File path.</param>
    /// <returns><see langword="true"/> for the image types in <see cref="FileTypes.Images"/>.</returns>
    public static bool CanConvert(string path) => FileTypes.Images.Contains(Path.GetExtension(path));

    /// <summary>Converts <paramref name="source"/>.</summary>
    /// <param name="source">Source image.</param>
    /// <param name="preset">Preset.</param>
    /// <param name="fallbackSubfolder">Folder name used when the preset has no output folder; <see langword="null"/> for next to the source.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The output path.</returns>
    public async Task<string> ConvertAsync(string source, ConversionPreset preset, string? fallbackSubfolder, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preset);
        var format = PresetFormats.Normalize(preset.Format)
            ?? throw new InvalidOperationException($"preset \"{preset.Name}\" has an unknown format \"{preset.Format}\"");
        var (magickFormat, extension) = ImageCodec.Targets[format];
        var options = ImageOptions.From(preset, _config.Settings.JpegQuality);
        var directory = PresetNaming.OutputDirectory(source, preset, fallbackSubfolder);
        var name = PresetNaming.BaseName(source, preset, DateOnly.FromDateTime(_time.GetLocalNow().DateTime));

        var output = OutputPaths.ReserveNamed(directory, name, extension, source);
        try
        {
            await Task.Run(() => ImageCodec.Convert(source, output, magickFormat, options, ct), ct).ConfigureAwait(false);
            if (new FileInfo(output).Length == 0)
            {
                throw new InvalidOperationException("the converter produced an empty file");
            }

            return output;
        }
        catch
        {
            OutputPaths.Release(output);
            throw;
        }
    }
}
