using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Presets;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>
/// <c>image.convert</c>: converts the selected images. Args: <c>format</c> = <c>png</c>, <c>jpg</c>, <c>webp</c>, <c>avif</c>,
/// <c>jxl</c>, <c>gif</c>, <c>ico</c> (16–256 px, multi-size), <c>bmp</c>, <c>tiff</c> or <c>pdf</c> (JPG/WEBP/AVIF/JXL use
/// <c>jpegQuality</c> from settings; output <c>photo (converted).png</c> next to the source), or <c>preset</c> = the name of a
/// preset in <c>presets.json</c> (its format, size, quality, folder and file name).
/// </summary>
public sealed class ImageConvertAction : ConversionAction
{
    private readonly IConfigStore _config;
    private readonly PresetConverter _presets;

    /// <summary>Initializes a new instance of the <see cref="ImageConvertAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="config">Settings (quality) and presets.</param>
    public ImageConvertAction(IToastService toast, IConfigStore config)
        : base(toast)
    {
        _config = config;
        _presets = new PresetConverter(config, TimeProvider.System);
    }

    /// <inheritdoc />
    public override string Id => "image.convert";

    /// <inheritdoc />
    public override string Title => "Convert image";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Images;

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context)
    {
        if (ActionArgs.Get(args, "preset") is { } name)
        {
            return Preset(args) is null ? $"There is no preset named \"{name}\". Settings → Presets lists them." : null;
        }

        return ActionArgs.Get(args, "format") is { } format && ImageCodec.Targets.ContainsKey(format)
            ? null
            : $"This slice needs \"format\" (one of {string.Join(", ", ImageCodec.Targets.Keys.Distinct(StringComparer.OrdinalIgnoreCase))}) or \"preset\".";
    }

    /// <inheritdoc />
    protected override string ProgressTitle(IReadOnlyDictionary<string, string> args) =>
        Preset(args) is { } preset ? $"Converting with {preset.Name}" : $"Converting to {ActionArgs.Get(args, "format")?.ToUpperInvariant()}";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        if (Preset(args) is { } preset)
        {
            return [await _presets.ConvertAsync(source, preset, fallbackSubfolder: null, ct).ConfigureAwait(false)];
        }

        var (format, extension) = ImageCodec.Targets[ActionArgs.Get(args, "format")!];
        var quality = (uint)_config.Settings.JpegQuality;
        var output = await WriteOutputAsync(source, extension, "converted", path =>
            Task.Run(() => ImageCodec.Convert(source, path, format, quality, ct), ct)).ConfigureAwait(false);
        return [output];
    }

    private ConversionPreset? Preset(IReadOnlyDictionary<string, string> args) =>
        ActionArgs.Get(args, "preset") is { } name ? _config.Presets?.Find(name) : null;
}
