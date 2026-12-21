using System.Globalization;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using PdfSharp.Pdf.IO;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary><c>pdf.split</c>: writes every page of each selected PDF to its own file: <c>report (page 1).pdf</c>, ….</summary>
public sealed class PdfSplitAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="PdfSplitAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public PdfSplitAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "pdf.split";

    /// <inheritdoc />
    public override string Title => "Split PDF";

    /// <inheritdoc />
    public override string Icon => "\uE8C6";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Pdf;

    /// <inheritdoc />
    protected override int MaxParallelism => 2;

    /// <inheritdoc />
    protected override Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        return Task.Run<IReadOnlyList<string>>(
            () =>
            {
                var outputs = new List<string>();
                try
                {
                    using var loaded = PdfFiles.Open(source, PdfDocumentOpenMode.Import);
                    for (var page = 0; page < loaded.PageCount; page++)
                    {
                        ct.ThrowIfCancellationRequested();
                        var output = OutputPaths.Reserve(source, ".pdf", string.Create(CultureInfo.InvariantCulture, $"page {page + 1}"));
                        outputs.Add(output);
                        using var single = PdfFiles.Create();
                        single.AddPage(loaded.Pages[page]);
                        PdfFiles.Save(single, output);
                    }

                    return outputs;
                }
                catch
                {
                    // All or nothing per source file: no half-split documents are left behind.
                    outputs.ForEach(OutputPaths.Release);
                    throw;
                }
            },
            ct);
    }
}
