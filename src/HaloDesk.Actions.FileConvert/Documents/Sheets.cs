using System.Globalization;
using System.Text;
using ExcelDataReader;
using ExcelNumberFormat;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>Reads workbooks (.xlsx, .xlsm, .xls) as the text shown in the cells and writes CSV or Markdown.</summary>
internal static class Sheets
{
    // Old .xls files use legacy code pages (e.g. Windows-1252) that .NET does not load by default.
    static Sheets() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Reads every sheet.</summary>
    /// <param name="path">Workbook.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The sheets.</returns>
    public static IReadOnlyList<Sheet> Read(string path, CancellationToken ct)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var formats = new Dictionary<string, NumberFormat>(StringComparer.Ordinal);
        var sheets = new List<Sheet>();
        do
        {
            var rows = new List<IReadOnlyList<string>>();
            while (reader.Read())
            {
                ct.ThrowIfCancellationRequested();
                rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(i => Show(reader, i, formats))]);
            }

            while (rows.Count > 0 && rows[^1].All(c => c.Length == 0))
            {
                rows.RemoveAt(rows.Count - 1);
            }

            var width = rows.Select(r => r.Select((c, i) => c.Length > 0 ? i + 1 : 0).DefaultIfEmpty().Max()).DefaultIfEmpty().Max();
            sheets.Add(new Sheet(reader.Name, [.. rows.Select(r => (IReadOnlyList<string>)[.. r.Take(width)])]));
        }
        while (reader.NextResult());

        return sheets;
    }

    /// <summary>Writes CSV with commas.</summary>
    /// <param name="sheet">Sheet.</param>
    /// <returns>The CSV.</returns>
    public static string ToCsv(Sheet sheet)
    {
        var text = new StringBuilder();
        foreach (var row in sheet.Rows)
        {
            text.AppendJoin(',', row.Select(Quote)).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>Writes a Markdown table; the first row is its header.</summary>
    /// <param name="sheet">Sheet.</param>
    /// <returns>The Markdown.</returns>
    public static string ToMarkdown(Sheet sheet)
    {
        if (sheet.Rows.Count == 0)
        {
            return string.Empty;
        }

        var rows = sheet.Rows.Select(r => MarkdownTable.Row(r.Select(MarkdownTable.Escape))).ToList();
        rows.Insert(1, MarkdownTable.Divider(sheet.Rows[0].Count));
        return string.Join(Environment.NewLine, rows) + Environment.NewLine;
    }

    private static string Show(IExcelDataReader reader, int column, Dictionary<string, NumberFormat> formats)
    {
        if (reader.GetCellError(column) is { } error)
        {
            return error switch
            {
                CellError.NULL => "#NULL!",
                CellError.DIV0 => "#DIV/0!",
                CellError.VALUE => "#VALUE!",
                CellError.REF => "#REF!",
                CellError.NAME => "#NAME?",
                CellError.NUM => "#NUM!",
                CellError.NA => "#N/A",
                _ => "#ERROR!",
            };
        }

        var value = reader.GetValue(column);
        switch (value)
        {
            case null:
                return string.Empty;
            case string text:
                return text;
            case bool flag:
                return flag ? "TRUE" : "FALSE";
        }

        var code = reader.GetNumberFormatString(column, CultureInfo.InvariantCulture) ?? "General";
        if (!formats.TryGetValue(code, out var format))
        {
            formats[code] = format = new NumberFormat(code);
        }

        return format.IsValid ? format.Format(value, CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string Quote(string cell) =>
        cell.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : cell;

    /// <summary>One worksheet.</summary>
    /// <param name="Name">Sheet name.</param>
    /// <param name="Rows">Rows of cell text; empty rows and columns at the end are left out.</param>
    internal sealed record Sheet(string Name, IReadOnlyList<IReadOnlyList<string>> Rows);
}
