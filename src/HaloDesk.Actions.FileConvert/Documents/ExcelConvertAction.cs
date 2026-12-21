using System.Text;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>excel.convert</c>: converts workbooks. Args: <c>format</c> = <c>csv</c> (one file per sheet),
/// <c>md</c> (a Markdown table per sheet) or <c>xlsx</c> (an old XLS to XLSX, with the office suite on this PC). A workbook with several sheets gives
/// <c>name (Sheet1).csv</c>, <c>name (Sheet2).csv</c>, …; one sheet gives <c>name (converted).csv</c>.
/// </summary>
public sealed class ExcelConvertAction : ConversionAction
{
    private static readonly string[] Formats = ["csv", "md", "xlsx"];

    private readonly IOfficeApps _office;

    /// <summary>Initializes a new instance of the <see cref="ExcelConvertAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="office">The office suite on this PC.</param>
    public ExcelConvertAction(IToastService toast, IOfficeApps office)
        : base(toast) => _office = office;

    /// <inheritdoc />
    public override string Id => "excel.convert";

    /// <inheritdoc />
    public override string Title => "Convert workbook";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => FileTypes.Excel;

    /// <inheritdoc />
    protected override int MaxParallelism => 2;

    /// <summary>Gets the output suffix for one sheet: <c>converted</c> for a single sheet, else the sheet's name.</summary>
    /// <param name="sheetName">Sheet name.</param>
    /// <param name="sheetCount">Sheets in the workbook.</param>
    /// <returns>The suffix, safe for a file name.</returns>
    public static string SheetSuffix(string sheetName, int sheetCount)
    {
        if (sheetCount <= 1)
        {
            return "converted";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string([.. (sheetName ?? string.Empty).Select(c => invalid.Contains(c) ? '_' : c)]).Trim();
        return clean.Length == 0 ? "sheet" : clean;
    }

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context) =>
        Formats.Contains(ActionArgs.Get(args, "format")?.ToLowerInvariant())
            ? null
            : "Set \"format\" to csv, md or xlsx.";

    /// <inheritdoc />
    protected override string ProgressTitle(IReadOnlyDictionary<string, string> args) =>
        $"Converting to {(ActionArgs.Get(args, "format") ?? string.Empty).ToUpperInvariant()}";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var format = ActionArgs.Get(args, "format")!.ToLowerInvariant();
        if (format == "xlsx" && string.Equals(Path.GetExtension(source), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"{Path.GetFileName(source)} is already .xlsx");
        }

        if (format == "xlsx")
        {
            return [await WriteOutputAsync(source, ".xlsx", "converted", path => _office.ConvertAsync(source, path, format, ct)).ConfigureAwait(false)];
        }

        return await Task.Run<IReadOnlyList<string>>(
            () =>
            {
                var outputs = new List<string>();
                try
                {
                    var sheets = Sheets.Read(source, ct);
                    foreach (var sheet in sheets)
                    {
                        ct.ThrowIfCancellationRequested();
                        var output = OutputPaths.Reserve(source, "." + format, SheetSuffix(sheet.Name, sheets.Count));
                        outputs.Add(output);

                        // Excel recognizes UTF-8 in a CSV only by its byte order mark.
                        File.WriteAllText(output, format == "csv" ? Sheets.ToCsv(sheet) : Sheets.ToMarkdown(sheet), new UTF8Encoding(format == "csv"));
                    }

                    return outputs;
                }
                catch
                {
                    outputs.ForEach(OutputPaths.Release);
                    throw;
                }
            },
            ct).ConfigureAwait(false);
    }
}
