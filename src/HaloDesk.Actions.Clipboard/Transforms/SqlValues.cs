using System.Globalization;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>
/// Values copied from a results grid, Excel or a list, turned into SQL literals. Shared by <c>clipboard.sqlInList</c> and
/// <c>sql.lookup</c>.
/// </summary>
internal static class SqlValues
{
    /// <summary>
    /// Splits text on new lines, tabs and commas. Quotes around values are removed; blanks, <c>NULL</c> cells and duplicates are
    /// dropped. A header row copied with the grid (one text value above only numbers) is dropped too.
    /// </summary>
    /// <param name="text">Copied text.</param>
    /// <returns>The values in order.</returns>
    public static List<string> Parse(string text)
    {
        var values = text
            .Split(['\r', '\n', '\t', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => v.Trim('\'', '"'))
            .Where(v => v.Length > 0 && !v.Equals("NULL", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (values.Count > 1 && !IsNumber(values[0]) && values.Skip(1).All(IsNumber))
        {
            values.RemoveAt(0);
        }

        return values;
    }

    /// <summary>Gets a value indicating whether every value is a number (and can stay unquoted).</summary>
    /// <param name="values">Values.</param>
    /// <returns><see langword="true"/> if all are numbers.</returns>
    public static bool AllNumbers(IEnumerable<string> values) => values.All(IsNumber);

    /// <summary>Quotes a value as a string literal, doubling single quotes: <c>O'Brien</c> becomes <c>'O''Brien'</c>.</summary>
    /// <param name="value">Value.</param>
    /// <returns>The literal.</returns>
    public static string Quote(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>Formats values as a comma-separated list: bare when all are numbers, otherwise all quoted.</summary>
    /// <param name="values">Values.</param>
    /// <returns>The list, e.g. <c>1, 2</c> or <c>'a', 'b'</c>.</returns>
    public static string List(IReadOnlyCollection<string> values)
    {
        var numeric = AllNumbers(values);
        return string.Join(", ", values.Select(v => numeric ? v : Quote(v)));
    }

    private static bool IsNumber(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
}
