using System.Globalization;
using System.Text;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>A PDF action that loads each selected PDF, changes it and saves a copy next to it (<c>name (suffix).pdf</c>).</summary>
public abstract class PdfEditAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="PdfEditAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    protected PdfEditAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Pdf;

    /// <inheritdoc />
    protected override int MaxParallelism => 2;

    /// <summary>Gets the text in parentheses after the output name.</summary>
    protected abstract string Suffix { get; }

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var output = await WriteOutputAsync(source, ".pdf", Suffix, path => Task.Run(
            () =>
            {
                using var document = PdfFiles.Open(source, PdfDocumentOpenMode.Modify);
                Edit(document, args, ct);
                PdfFiles.Save(document, path);
            },
            ct)).ConfigureAwait(false);
        return [output];
    }

    /// <summary>Changes the loaded document in memory.</summary>
    /// <param name="document">The document.</param>
    /// <param name="args">Slice arguments.</param>
    /// <param name="ct">Cancellation.</param>
    protected abstract void Edit(PdfDocument document, IReadOnlyDictionary<string, string> args, CancellationToken ct);
}

/// <summary><c>pdf.rotate</c>: rotates every page clockwise. Args: <c>degrees</c> = <c>90</c> (default), <c>180</c> or <c>270</c>.</summary>
public sealed class PdfRotateAction : PdfEditAction
{
    /// <summary>Initializes a new instance of the <see cref="PdfRotateAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public PdfRotateAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "pdf.rotate";

    /// <inheritdoc />
    public override string Title => "Rotate pages";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override string Suffix => "rotated";

    /// <summary>Adds <paramref name="degrees"/> to a page's rotation.</summary>
    /// <param name="current">Current rotation in degrees (a PDF may also store it as a negative number).</param>
    /// <param name="degrees">90, 180 or 270.</param>
    /// <returns>The new rotation: 0, 90, 180 or 270.</returns>
    public static int Add(int current, int degrees) => (((current + degrees) % 360) + 360) % 360;

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context) =>
        Degrees(args) is null ? "\"degrees\" must be 90, 180 or 270." : null;

    /// <inheritdoc />
    protected override void Edit(PdfDocument document, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        var degrees = Degrees(args)!.Value;
        foreach (var page in document.Pages)
        {
            ct.ThrowIfCancellationRequested();
            page.Rotate = Add(page.Rotate, degrees);
        }
    }

    private static int? Degrees(IReadOnlyDictionary<string, string> args) => (ActionArgs.Get(args, "degrees") ?? "90") switch
    {
        "90" => 90,
        "180" => 180,
        "270" => 270,
        _ => null,
    };
}

/// <summary><c>pdf.pageNumbers</c>: writes "Page N of M" at the bottom center of every page.</summary>
public sealed class PdfPageNumbersAction : PdfEditAction
{
    /// <summary>Initializes a new instance of the <see cref="PdfPageNumbersAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public PdfPageNumbersAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "pdf.pageNumbers";

    /// <inheritdoc />
    public override string Title => "Page numbers";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override string Suffix => "numbered";

    /// <inheritdoc />
    protected override void Edit(PdfDocument document, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        var font = new XFont("Arial", 9);
        var count = document.PageCount;
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var graphics = XGraphics.FromPdfPage(document.Pages[i], XGraphicsPdfPageOptions.Append);
            var text = string.Create(CultureInfo.InvariantCulture, $"Page {i + 1} of {count}");
            var size = graphics.MeasureString(text, font);
            graphics.DrawString(text, font, XBrushes.DimGray, (graphics.PageSize.Width - size.Width) / 2, graphics.PageSize.Height - 15);
        }
    }
}

/// <summary><c>pdf.toText</c>: saves the text of a PDF as <c>name (text).txt</c> (scanned pages without text give nothing).</summary>
public sealed class PdfToTextAction : ConversionAction
{
    /// <summary>Initializes a new instance of the <see cref="PdfToTextAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public PdfToTextAction(IToastService toast)
        : base(toast)
    {
    }

    /// <inheritdoc />
    public override string Id => "pdf.toText";

    /// <inheritdoc />
    public override string Title => "Extract text";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Pdf;

    /// <inheritdoc />
    protected override int MaxParallelism => 2;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var output = await WriteOutputAsync(source, ".txt", "text", path => Task.Run(
            () =>
            {
                using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var document = UglyToad.PdfPig.PdfDocument.Open(input);
                var text = new StringBuilder();
                foreach (var page in document.GetPages())
                {
                    ct.ThrowIfCancellationRequested();
                    text.AppendLine(ContentOrderTextExtractor.GetText(page)).AppendLine();
                }

                if (text.ToString().Trim().Length == 0)
                {
                    throw new InvalidOperationException($"{Path.GetFileName(source)} has no text (scanned pages need OCR)");
                }

                File.WriteAllText(path, text.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            },
            ct)).ConfigureAwait(false);
        return [output];
    }
}
