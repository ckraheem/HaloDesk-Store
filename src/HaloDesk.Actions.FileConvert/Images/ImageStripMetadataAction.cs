using HaloDesk.Core.Notifications;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>
/// <c>image.stripMetadata</c>: removes EXIF (including GPS location), XMP, IPTC and comments. The image is first rotated
/// according to its EXIF orientation so it still displays the right way up. Output: <c>photo (no metadata).jpg</c>.
/// </summary>
public sealed class ImageStripMetadataAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="ImageStripMetadataAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public ImageStripMetadataAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "image.stripMetadata";

    /// <inheritdoc />
    public override string Title => "Strip metadata";

    /// <inheritdoc />
    public override string Icon => "\uE72E";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Images;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var output = await WriteOutputAsync(source, Path.GetExtension(source), "no metadata", path =>
            Task.Run(
                () => ImageCodec.Edit(
                    source,
                    path,
                    image =>
                    {
                        image.AutoOrient();
                        image.Strip();
                    },
                    ct),
                ct)).ConfigureAwait(false);
        return [output];
    }
}
