using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>office.toPdf</c>: converts Word (.docx, .doc, .rtf), Excel (.xlsx, .xls) and PowerPoint (.pptx) files to PDF with the
/// Microsoft Office or LibreOffice on this PC. Output: <c>report (converted).pdf</c>.
/// </summary>
public sealed class OfficeToPdfAction : ConversionAction
{
    private static readonly HashSet<string> Office =
        new(FileTypes.Word.Concat(FileTypes.Excel).Concat(FileTypes.PowerPoint), StringComparer.OrdinalIgnoreCase);

    private readonly IOfficeApps _office;

    /// <summary>Initializes a new instance of the <see cref="OfficeToPdfAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="office">The office suite on this PC.</param>
    public OfficeToPdfAction(IToastService toast, IOfficeApps office)
        : base(toast) => _office = office;

    /// <inheritdoc />
    public override string Id => "office.toPdf";

    /// <inheritdoc />
    public override string Title => "Convert to PDF";

    /// <inheritdoc />
    public override string Icon => "\uEA90";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => Office;

    /// <inheritdoc />
    protected override int MaxParallelism => 1; // the office suite takes one file at a time

    /// <inheritdoc />
    public override bool CanExecute(ActionContext context) =>
        context is not null && FileTypes.Matching(context.SelectedFiles, Office).Count > 0
        && context.SelectedFiles.All(f => Office.Contains(Path.GetExtension(f)) || FileTypes.Pdf.Contains(Path.GetExtension(f)));

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var output = await WriteOutputAsync(source, ".pdf", "converted", path => _office.ConvertAsync(source, path, "pdf", ct)).ConfigureAwait(false);
        return [output];
    }
}
