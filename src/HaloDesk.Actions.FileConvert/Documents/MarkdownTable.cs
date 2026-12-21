using System.Text;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>Writes Markdown tables and escapes text for Markdown.</summary>
internal static class MarkdownTable
{
    private const string Special = "\\`*_[]<>|";

    /// <summary>Escapes the characters Markdown would treat as formatting.</summary>
    /// <param name="text">Text.</param>
    /// <returns>Markdown that shows the same text.</returns>
    public static string Escape(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (Special.Contains(c, StringComparison.Ordinal))
            {
                result.Append('\\');
            }

            result.Append(c);
        }

        return result.ToString();
    }

    /// <summary>Writes one row.</summary>
    /// <param name="cells">Cells, already escaped.</param>
    /// <returns>The row, on one line.</returns>
    public static string Row(IEnumerable<string> cells) =>
        "| " + string.Join(" | ", cells.Select(c => c.Replace("  \n", "<br>", StringComparison.Ordinal).ReplaceLineEndings("<br>"))) + " |";

    /// <summary>Writes the line under the header row.</summary>
    /// <param name="columns">Number of columns.</param>
    /// <returns>The line.</returns>
    public static string Divider(int columns) => "|" + string.Concat(Enumerable.Repeat(" --- |", columns));
}
