using FFMpegCore;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;

namespace HaloDesk.Actions.FileConvert.Media;

/// <summary>
/// <c>media.convert</c>: converts videos with ffmpeg (FFMpegCore). Args: <c>preset</c> = <c>mp3</c> (audio track),
/// <c>720p</c> (H.264/AAC MP4, never upscaled) or <c>gif</c> (first 10 seconds, 12 fps, 480 px wide).
/// Unavailable (<see cref="CanExecute"/> = false) unless <c>ffmpegPath</c> in settings points to ffmpeg.
/// </summary>
public sealed class MediaConvertAction : ConversionAction
{
    /// <summary>The presets, keyed by the <c>preset</c> argument. The ffmpeg options are constants; no user text is added.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Extension, string Suffix, string Title, string Options)> Presets =
        new Dictionary<string, (string, string, string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["mp3"] = (".mp3", "audio", "Extracting MP3", "-vn -c:a libmp3lame -q:a 2"),
            ["720p"] = (".mp4", "720p", "Converting to 720p", "-c:v libx264 -preset veryfast -crf 23 -vf scale=-2:'min(720,ih)' -c:a aac -b:a 160k -movflags +faststart"),
            ["gif"] = (".gif", "converted", "Converting to GIF", "-t 10 -vf fps=12,scale=480:-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse -loop 0"),
        };

    private readonly IConfigStore _config;

    /// <summary>Initializes a new instance of the <see cref="MediaConvertAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="config">Settings (<c>ffmpegPath</c>).</param>
    public MediaConvertAction(IToastService toast, IConfigStore config)
        : base(toast) => _config = config;

    /// <inheritdoc />
    public override string Id => "media.convert";

    /// <inheritdoc />
    public override string Title => "Convert video";

    /// <inheritdoc />
    public override string Icon => "\uE714";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Video;

    /// <inheritdoc />
    protected override int MaxParallelism => 1; // ffmpeg already uses every core

    /// <inheritdoc />
    public override bool CanExecute(ActionContext context) => base.CanExecute(context) && FfmpegFolder(_config.Settings.FfmpegPath) is not null;

    /// <summary>Resolves <c>ffmpegPath</c> (the exe or its folder) to the folder that contains <c>ffmpeg.exe</c>.</summary>
    /// <param name="configured">The configured path.</param>
    /// <returns>The folder, or <see langword="null"/> if ffmpeg is not there.</returns>
    public static string? FfmpegFolder(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        var path = Environment.ExpandEnvironmentVariables(configured.Trim().Trim('"'));
        var folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        return folder is not null && File.Exists(Path.Combine(folder, "ffmpeg.exe")) ? folder : null;
    }

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context)
    {
        if (FfmpegFolder(_config.Settings.FfmpegPath) is null)
        {
            return "Set \"ffmpegPath\" in settings.json to your ffmpeg.exe to convert videos.";
        }

        return ActionArgs.Get(args, "preset") is { } preset && Presets.ContainsKey(preset)
            ? null
            : "This slice needs \"preset\": mp3, 720p or gif.";
    }

    /// <inheritdoc />
    protected override string ProgressTitle(IReadOnlyDictionary<string, string> args) => Presets[ActionArgs.Get(args, "preset")!].Title;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var preset = Presets[ActionArgs.Get(args, "preset")!];
        var ffOptions = new FFOptions { BinaryFolder = FfmpegFolder(_config.Settings.FfmpegPath)! };
        var output = await WriteOutputAsync(source, preset.Extension, preset.Suffix, async path =>
        {
            var ok = await FFMpegArguments
                .FromFileInput(source)
                .OutputToFile(path, overwrite: true, options => options.WithCustomArgument(preset.Options))
                .CancellableThrough(ct)
                .ProcessAsynchronously(throwOnError: true, ffOptions)
                .ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (!ok)
            {
                throw new InvalidOperationException("ffmpeg reported an error");
            }
        }).ConfigureAwait(false);
        return [output];
    }
}
