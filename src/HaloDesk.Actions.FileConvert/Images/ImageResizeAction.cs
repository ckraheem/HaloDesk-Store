using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using ImageMagick;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>
/// <c>image.resize</c>: scales the selected images, keeping their format. Args: <c>percent</c> (1–400, default 50).
/// Output: <c>photo (50%).jpg</c>, or <c>photo (half size).jpg</c> for 50 %.
/// </summary>
public sealed class ImageResizeAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="ImageResizeAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public ImageResizeAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "image.resize";

    /// <inheritdoc />
    public override string Title => "Resize image";

    /// <inheritdoc />
    public override string Icon => "\uE73F";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Images;

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context) =>
        Percent(args) is null ? "\"percent\" must be a whole number from 1 to 400." : null;

    /// <inheritdoc />
    protected override string ProgressTitle(IReadOnlyDictionary<string, string> args) =>
        string.Create(CultureInfo.InvariantCulture, $"Resizing to {Percent(args)}%");

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var percent = Percent(args)!.Value;
        var suffix = percent == 50 ? "half size" : string.Create(CultureInfo.InvariantCulture, $"{percent}%");
        var output = await WriteOutputAsync(source, Path.GetExtension(source), suffix, path =>
            Task.Run(() => ImageCodec.Edit(source, path, image => image.Resize(new Percentage(percent)), ct), ct)).ConfigureAwait(false);
        return [output];
    }

    private static int? Percent(IReadOnlyDictionary<string, string> args)
    {
        var raw = ActionArgs.Get(args, "percent") ?? "50";
        return int.TryParse(raw.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var p) && p is >= 1 and <= 400 ? p : null;
    }
}
