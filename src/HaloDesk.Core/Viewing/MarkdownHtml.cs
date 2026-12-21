using System.Text;
using System.Text.RegularExpressions;

namespace HaloDesk.Core.Viewing;

/// <summary>
/// A small Markdown to HTML converter for previews: headings, paragraphs, emphasis, inline and fenced code, lists (nested),
/// block quotes, rules, links, images and pipe tables. Raw HTML in the Markdown is shown as text, never rendered.
/// </summary>
public static partial class MarkdownHtml
{
    /// <summary>Converts Markdown to HTML.</summary>
    /// <param name="markdown">Markdown text.</param>
    /// <returns>HTML (a fragment).</returns>
    public static string Convert(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var sb = new StringBuilder(markdown.Length * 2);
        Blocks(sb, markdown.ReplaceLineEndings("\n").Split('\n'), 0);
        return sb.ToString();
    }

    private static void Blocks(StringBuilder sb, string[] lines, int nesting)
    {
        var paragraph = new List<string>();
        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (line.Trim().Length == 0)
            {
                FlushParagraph(sb, paragraph);
                i++;
                continue;
            }

            if (Fence().Match(line) is { Success: true } fence)
            {
                FlushParagraph(sb, paragraph);
                var marker = fence.Groups[1].Value;
                var code = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith(marker, StringComparison.Ordinal))
                {
                    code.Add(lines[i++]);
                }

                i++; // closing fence
                sb.Append("<pre><code>").Append(ViewerPage.Encode(string.Join('\n', code))).Append("</code></pre>");
                continue;
            }

            if (Heading().Match(line) is { Success: true } heading)
            {
                FlushParagraph(sb, paragraph);
                var level = heading.Groups[1].Length;
                sb.Append("<h").Append(level).Append('>').Append(Inline(heading.Groups[2].Value.TrimEnd('#', ' '))).Append("</h").Append(level).Append('>');
                i++;
                continue;
            }

            if (Rule().IsMatch(line))
            {
                FlushParagraph(sb, paragraph);
                sb.Append("<hr>");
                i++;
                continue;
            }

            if (line.TrimStart().StartsWith('>'))
            {
                FlushParagraph(sb, paragraph);
                var quoted = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith('>'))
                {
                    var q = lines[i++].TrimStart()[1..];
                    quoted.Add(q.StartsWith(' ') ? q[1..] : q);
                }

                sb.Append("<blockquote>");
                if (nesting < 8)
                {
                    Blocks(sb, [.. quoted], nesting + 1);
                }

                sb.Append("</blockquote>");
                continue;
            }

            // A list may interrupt a paragraph (as in CommonMark) when it is a bullet list or starts at 1.
            if (ListItem().Match(line) is { Success: true } start
                && (paragraph.Count == 0 || !char.IsDigit(start.Groups[2].Value[0]) || start.Groups[2].Value[..^1] == "1"))
            {
                FlushParagraph(sb, paragraph);
                i = List(sb, lines, i, nesting);
                continue;
            }

            if (paragraph.Count == 0 && i + 1 < lines.Length && line.Contains('|', StringComparison.Ordinal) && TableSeparator().IsMatch(lines[i + 1]))
            {
                i = Table(sb, lines, i);
                continue;
            }

            if (paragraph.Count == 0 && (line.StartsWith("    ", StringComparison.Ordinal) || line.StartsWith('\t')))
            {
                var code = new List<string>();
                while (i < lines.Length && (lines[i].StartsWith("    ", StringComparison.Ordinal) || lines[i].StartsWith('\t') || lines[i].Trim().Length == 0))
                {
                    code.Add(lines[i].StartsWith('\t') ? lines[i][1..] : lines[i].Length >= 4 ? lines[i][4..] : string.Empty);
                    i++;
                }

                sb.Append("<pre><code>").Append(ViewerPage.Encode(string.Join('\n', code).TrimEnd('\n'))).Append("</code></pre>");
                continue;
            }

            paragraph.Add(line);
            i++;
        }

        FlushParagraph(sb, paragraph);
    }

    private static int List(StringBuilder sb, string[] lines, int i, int nesting)
    {
        var first = ListItem().Match(lines[i]);
        var ordered = char.IsDigit(first.Groups[2].Value[0]);
        var indent = first.Groups[1].Length;
        sb.Append(ordered ? "<ol>" : "<ul>");
        while (i < lines.Length && ListItem().Match(lines[i]) is { Success: true } item && item.Groups[1].Length == indent
            && char.IsDigit(item.Groups[2].Value[0]) == ordered)
        {
            var contentIndent = item.Length;
            var body = new List<string> { lines[i][contentIndent..] };
            i++;

            // The item continues with lines indented past its marker (nested lists, wrapped text), and with blank lines between them.
            while (i < lines.Length)
            {
                var next = lines[i];
                var nextIndent = next.Length - next.TrimStart().Length;
                if (next.Trim().Length == 0)
                {
                    if (i + 1 < lines.Length && lines[i + 1].Length - lines[i + 1].TrimStart().Length > indent)
                    {
                        body.Add(string.Empty);
                        i++;
                        continue;
                    }

                    break;
                }

                if (nextIndent > indent)
                {
                    body.Add(next[Math.Min(nextIndent, contentIndent)..]);
                    i++;
                }
                else if (ListItem().IsMatch(next) || Heading().IsMatch(next) || Fence().IsMatch(next))
                {
                    break;
                }
                else
                {
                    body.Add(next.TrimStart()); // a lazy continuation of the item's text
                    i++;
                }
            }

            var inner = new StringBuilder();
            if (nesting < 8)
            {
                Blocks(inner, [.. body], nesting + 1);
            }

            var html = inner.ToString();
            if (html.StartsWith("<p>", StringComparison.Ordinal) && html.IndexOf("<p>", 3, StringComparison.Ordinal) < 0)
            {
                html = string.Concat(html.AsSpan(3, html.IndexOf("</p>", StringComparison.Ordinal) - 3), html.AsSpan(html.IndexOf("</p>", StringComparison.Ordinal) + 4)); // tight item
            }

            sb.Append("<li>").Append(html).Append("</li>");
        }

        sb.Append(ordered ? "</ol>" : "</ul>");
        return i;
    }

    private static int Table(StringBuilder sb, string[] lines, int i)
    {
        var header = Cells(lines[i]);
        var aligns = Cells(lines[i + 1]).Select(c => c.StartsWith(':') && c.EndsWith(':') ? "center" : c.EndsWith(':') ? "right" : null).ToList();
        sb.Append("<table><thead><tr>");
        for (var c = 0; c < header.Count; c++)
        {
            sb.Append(Cell("th", header[c], c < aligns.Count ? aligns[c] : null));
        }

        sb.Append("</tr></thead><tbody>");
        i += 2;
        while (i < lines.Length && lines[i].Contains('|', StringComparison.Ordinal) && lines[i].Trim().Length > 0)
        {
            var row = Cells(lines[i++]);
            sb.Append("<tr>");
            for (var c = 0; c < header.Count; c++)
            {
                sb.Append(Cell("td", c < row.Count ? row[c] : string.Empty, c < aligns.Count ? aligns[c] : null));
            }

            sb.Append("</tr>");
        }

        sb.Append("</tbody></table>");
        return i;
    }

    private static string Cell(string tag, string text, string? align) =>
        $"<{tag}{(align is null ? string.Empty : $" style=\"text-align:{align}\"")}>{Inline(text)}</{tag}>";

    private static List<string> Cells(string line)
    {
        var t = line.Trim();
        if (t.StartsWith('|'))
        {
            t = t[1..];
        }

        if (t.EndsWith('|') && !t.EndsWith("\\|", StringComparison.Ordinal))
        {
            t = t[..^1];
        }

        return [.. CellSplit().Split(t).Select(c => c.Trim().Replace("\\|", "|", StringComparison.Ordinal))];
    }

    private static void FlushParagraph(StringBuilder sb, List<string> paragraph)
    {
        if (paragraph.Count == 0)
        {
            return;
        }

        sb.Append("<p>");
        for (var k = 0; k < paragraph.Count; k++)
        {
            var line = paragraph[k];
            sb.Append(Inline(line.Trim()));
            if (k < paragraph.Count - 1)
            {
                sb.Append(line.EndsWith("  ", StringComparison.Ordinal) ? "<br>" : "\n");
            }
        }

        sb.Append("</p>");
        paragraph.Clear();
    }

    /// <summary>Inline formatting. Text is encoded first, so any HTML in it shows as text.</summary>
    private static string Inline(string text)
    {
        var codes = new List<string>();
        var s = CodeSpan().Replace(text, m =>
        {
            codes.Add("<code>" + ViewerPage.Encode(m.Groups[2].Value.Trim()) + "</code>");
            return $"\u0001{codes.Count - 1}\u0002";
        });

        s = ViewerPage.Encode(s);
        s = Image().Replace(s, m => SafeUrl(m.Groups[2].Value) is { } url ? $"<img alt=\"{m.Groups[1].Value}\" src=\"{url}\">" : m.Groups[1].Value);
        s = Link().Replace(s, m => SafeUrl(m.Groups[2].Value) is { } url ? $"<a href=\"{url}\">{m.Groups[1].Value}</a>" : m.Groups[1].Value);
        s = AutoLink().Replace(s, m => $"<a href=\"{m.Groups[1].Value}\">{m.Groups[1].Value}</a>");
        s = Bold().Replace(s, "<strong>$2</strong>");
        s = Italic().Replace(s, "<em>$2</em>");
        s = Strike().Replace(s, "<del>$1</del>");
        return Placeholder().Replace(s, m => codes[int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)]);
    }

    /// <summary>Allows web, mail and in-page links only (the URL is already HTML-encoded).</summary>
    private static string? SafeUrl(string url)
    {
        var u = url.Trim();
        return u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || u.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || u.StartsWith('#')
            ? u.Replace("\"", "&quot;", StringComparison.Ordinal)
            : null;
    }

    [GeneratedRegex(@"^\s*(```+|~~~+)", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Fence();

    [GeneratedRegex(@"^ {0,3}(#{1,6})\s+(.*)$", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^ {0,3}([-*_])(\s*\1){2,}\s*$", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Rule();

    [GeneratedRegex(@"^(\s*)([-*+]|\d{1,9}[.)])\s+", RegexOptions.CultureInvariant, 200)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?\s*$", RegexOptions.CultureInvariant, 200)]
    private static partial Regex TableSeparator();

    [GeneratedRegex(@"(?<!\\)\|", RegexOptions.CultureInvariant, 200)]
    private static partial Regex CellSplit();

    [GeneratedRegex(@"(`+)(.+?)\1", RegexOptions.CultureInvariant, 200)]
    private static partial Regex CodeSpan();

    [GeneratedRegex(@"!\[([^\]]*)\]\(([^)\s]+)(?:\s+&quot;[^)]*&quot;)?\)", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Image();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)(?:\s+&quot;[^)]*&quot;)?\)", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Link();

    [GeneratedRegex(@"&lt;(https?://[^\s&]+)&gt;", RegexOptions.CultureInvariant, 200)]
    private static partial Regex AutoLink();

    [GeneratedRegex(@"(\*\*|__)(?=\S)(.+?)(?<=\S)\1", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Bold();

    [GeneratedRegex(@"(?<![\w*])(\*|_)(?=\S)(.+?)(?<=\S)\1(?![\w*])", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Italic();

    [GeneratedRegex(@"~~(?=\S)(.+?)(?<=\S)~~", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Strike();

    [GeneratedRegex("\u0001(\\d+)\u0002", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Placeholder();
}
