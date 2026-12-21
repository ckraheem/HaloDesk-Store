using System.Globalization;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>slides.toImages</c>: saves every slide of a PowerPoint file as a PNG next to it: <c>deck (slide 1).png</c>,
/// <c>deck (slide 2).png</c>, …
/// </summary>
public sealed class SlidesToImagesAction : ConversionAction
{
    private readonly IOfficeApps _office;

    /// <summary>Initializes a new instance of the <see cref="SlidesToImagesAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="office">The office suite on this PC.</param>
    public SlidesToImagesAction(IToastService toast, IOfficeApps office)
        : base(toast) => _office = office;

    /// <inheritdoc />
    public override string Id => "slides.toImages";

    /// <inheritdoc />
    public override string Title => "Slides to images";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.PowerPoint;

    /// <inheritdoc />
    protected override int MaxParallelism => 1;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var outputs = new List<string>();
        try
        {
            await _office.ExportSlidesAsync(
                source,
                (number, png) =>
                {
                    var output = OutputPaths.Reserve(source, ".png", string.Create(CultureInfo.InvariantCulture, $"slide {number}"));
                    outputs.Add(output);
                    File.Copy(png, output, overwrite: true);
                },
                ct).ConfigureAwait(false);
            return outputs;
        }
        catch
        {
            outputs.ForEach(OutputPaths.Release);
            throw;
        }
    }
}
