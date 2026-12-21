using HaloDesk.Core.Notifications;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary><c>image.grayscale</c>: grayscale copies in the same format. Output: <c>photo (grayscale).jpg</c>.</summary>
public sealed class ImageGrayscaleAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="ImageGrayscaleAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public ImageGrayscaleAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "image.grayscale";

    /// <inheritdoc />
    public override string Title => "Grayscale";

    /// <inheritdoc />
    public override string Icon => "\uE790";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Images;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var output = await WriteOutputAsync(source, Path.GetExtension(source), "grayscale", path =>
            Task.Run(() => ImageCodec.Edit(source, path, image => image.Grayscale(), ct), ct)).ConfigureAwait(false);
        return [output];
    }
}
