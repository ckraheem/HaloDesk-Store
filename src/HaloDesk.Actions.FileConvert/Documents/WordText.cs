using System.Globalization;
using System.Net;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// Reads the content of a .docx (headings, paragraphs, lists, tables, links, bold and italic, footnotes, text boxes) and writes
/// it as plain text, Markdown or HTML. Page layout, headers and footers are left out; pictures are kept in HTML only.
/// </summary>
internal sealed class WordText
{
    private readonly MainDocumentPart _main;
    private readonly Dictionary<string, Style> _styles;
    private readonly Dictionary<(int List, int Level), int> _counters = [];
    private readonly List<string> _notes = [];
    private readonly List<Block> _blocks = [];

    private WordText(MainDocumentPart main)
    {
        _main = main;
        _styles = (main.StyleDefinitionsPart?.Styles?.Elements<Style>() ?? [])
            .Where(s => s.StyleId?.Value is not null)
            .GroupBy(s => s.StyleId!.Value!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        ReadBlocks(main.Document?.Body, _blocks);
        for (var i = 0; i < _notes.Count; i++)
        {
            _blocks.Add(new NoteBlock(i + 1, _notes[i]));
        }
    }

    private abstract record Block;

    /// <summary>A stretch of text that looks the same, a picture (data URI) or a footnote number.</summary>
    private sealed record Span(string Text, bool Bold = false, bool Italic = false, string? Link = null, string? Image = null, int Note = 0)
    {
        public bool IsText => Image is null && Note == 0;

        public string Plain => Note > 0 ? string.Create(CultureInfo.InvariantCulture, $"[{Note}]") : Text;
    }

    private sealed record TextBlock(IReadOnlyList<Span> Spans, int Heading, int ListLevel, int? Number) : Block;

    private sealed record TableBlock(IReadOnlyList<IReadOnlyList<IReadOnlyList<Block>>> Rows) : Block;

    private sealed record NoteBlock(int Number, string Text) : Block;

    /// <summary>Reads a .docx, .docm or .dotx.</summary>
    /// <param name="path">File.</param>
    /// <returns>Its content.</returns>
    public static WordText Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var document = WordprocessingDocument.Open(stream, isEditable: false);
        return new WordText(document.MainDocumentPart ?? throw new InvalidOperationException($"{Path.GetFileName(path)} has no document in it"));
    }

    /// <summary>Writes plain text; table cells are separated by tabs.</summary>
    /// <returns>The text.</returns>
    public string ToPlainText()
    {
        var text = new StringBuilder();
        foreach (var block in _blocks)
        {
            text.AppendLine(Plain(block));
        }

        return text.ToString();
    }

    /// <summary>Writes Markdown.</summary>
    /// <returns>The Markdown.</returns>
    public string ToMarkdown()
    {
        var text = new StringBuilder();
        var inList = false;
        foreach (var block in _blocks)
        {
            var isItem = block is TextBlock { ListLevel: >= 0 };
            var line = Markdown(block);
            if (line.Length == 0)
            {
                continue;
            }

            // List items stay together; everything else is separated by an empty line.
            if (text.Length > 0 && !(isItem && inList))
            {
                text.AppendLine();
            }

            text.AppendLine(line);
            inList = isItem;
        }

        return text.ToString();
    }

    /// <summary>Writes one HTML page with the pictures inside it.</summary>
    /// <param name="title">Page title.</param>
    /// <returns>The HTML.</returns>
    public string ToHtml(string title)
    {
        var html = new StringBuilder("<!DOCTYPE html>\n<html>\n<head>\n<meta charset=\"utf-8\">\n<title>")
            .Append(WebUtility.HtmlEncode(title))
            .Append("</title>\n<style>body{font-family:Calibri,Segoe UI,sans-serif;max-width:50rem;margin:2rem auto;padding:0 1rem;line-height:1.5}")
            .Append("table{border-collapse:collapse}td{border:1px solid #999;padding:.3rem .6rem;vertical-align:top}img{max-width:100%}</style>\n</head>\n<body>\n");
        WriteHtml(html, _blocks);
        return html.Append("</body>\n</html>\n").ToString();
    }

    private static string Plain(Block block) => block switch
    {
        TextBlock p => Marker(p, "• ") + string.Concat(p.Spans.Select(s => s.Plain)).ReplaceLineEndings(),
        TableBlock t => string.Join(Environment.NewLine, t.Rows.Select(r => string.Join('\t', r.Select(c => OneLine(string.Join(' ', c.Select(Plain))))))),
        NoteBlock n => string.Create(CultureInfo.InvariantCulture, $"[{n.Number}] {n.Text}"),
        _ => string.Empty,
    };

    private static string Markdown(Block block)
    {
        switch (block)
        {
            case TextBlock p:
                var text = string.Concat(p.Spans.Select(Markdown)).Trim();
                return text.Length == 0 ? string.Empty
                    : p.Heading > 0 ? new string('#', p.Heading) + " " + OneLine(text)
                    : Marker(p, "- ") + text;
            case TableBlock t:
                var columns = t.Rows.Max(r => r.Count);
                var rows = t.Rows
                    .Select(r => MarkdownTable.Row(Enumerable.Range(0, columns).Select(i => i < r.Count ? MarkdownCell(r[i]) : string.Empty)))
                    .ToList();
                rows.Insert(1, MarkdownTable.Divider(columns));
                return string.Join(Environment.NewLine, rows);
            case NoteBlock n:
                return string.Create(CultureInfo.InvariantCulture, $"[^{n.Number}]: {MarkdownTable.Escape(n.Text)}");
            default:
                return string.Empty;
        }
    }

    // A Markdown table cannot hold another table, so a nested one becomes text.
    private static string MarkdownCell(IReadOnlyList<Block> cell) =>
        string.Join("<br>", cell.Select(b => b is TableBlock ? MarkdownTable.Escape(Plain(b)) : Markdown(b)).Where(m => m.Length > 0));

    private static string Markdown(Span span)
    {
        if (span.Note > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"[^{span.Note}]");
        }

        var text = MarkdownTable.Escape(span.Text).Replace("\n", "  \n", StringComparison.Ordinal);
        var core = text.Trim();
        if (core.Length > 0 && (span.Bold || span.Italic))
        {
            // The marks must touch the words: "**bold** next", not "**bold **next".
            var mark = span is { Bold: true, Italic: true } ? "***" : span.Bold ? "**" : "*";
            var start = text.IndexOf(core, StringComparison.Ordinal);
            text = text[..start] + mark + core + mark + text[(start + core.Length)..];
        }

        return span.Link is null || core.Length == 0 ? text : $"[{text}](<{span.Link}>)";
    }

    private static void WriteHtml(StringBuilder html, IReadOnlyList<Block> blocks)
    {
        // Open lists, innermost on top.
        var lists = new Stack<string>();
        foreach (var block in blocks)
        {
            if (block is TextBlock { ListLevel: >= 0 } item)
            {
                WriteItem(html, lists, item);
                continue;
            }

            CloseLists(html, lists, 0);
            switch (block)
            {
                case TextBlock { Spans.Count: > 0 } p:
                    var name = p.Heading > 0 ? string.Create(CultureInfo.InvariantCulture, $"h{p.Heading}") : "p";
                    html.Append('<').Append(name).Append('>');
                    WriteSpans(html, p.Spans);
                    html.Append("</").Append(name).Append(">\n");
                    break;
                case TableBlock t:
                    WriteTable(html, t);
                    break;
                case NoteBlock n:
                    html.Append(CultureInfo.InvariantCulture, $"<p><small>[{n.Number}] {WebUtility.HtmlEncode(n.Text)}</small></p>\n");
                    break;
            }
        }

        CloseLists(html, lists, 0);
    }

    private static void WriteItem(StringBuilder html, Stack<string> lists, TextBlock item)
    {
        var depth = item.ListLevel + 1;
        var tag = item.Number is null ? "ul" : "ol";
        CloseLists(html, lists, depth);
        if (lists.Count == depth && lists.Peek() != tag)
        {
            CloseLists(html, lists, depth - 1);
        }

        if (lists.Count == depth)
        {
            html.Append("</li>\n<li>");
        }

        while (lists.Count < depth)
        {
            lists.Push(tag);
            html.Append('<').Append(tag);
            if (item.Number is > 1 && lists.Count == depth)
            {
                html.Append(CultureInfo.InvariantCulture, $" start=\"{item.Number}\"");
            }

            html.Append(">\n<li>");
        }

        WriteSpans(html, item.Spans);
    }

    private static void CloseLists(StringBuilder html, Stack<string> lists, int depth)
    {
        while (lists.Count > depth)
        {
            html.Append("</li>\n</").Append(lists.Pop()).Append(">\n");
        }
    }

    private static void WriteTable(StringBuilder html, TableBlock table)
    {
        html.Append("<table>\n");
        foreach (var row in table.Rows)
        {
            html.Append("<tr>");
            foreach (var cell in row)
            {
                html.Append("<td>");
                if (cell is [TextBlock { ListLevel: < 0, Heading: 0 } only])
                {
                    WriteSpans(html, only.Spans);
                }
                else
                {
                    WriteHtml(html, cell);
                }

                html.Append("</td>");
            }

            html.Append("</tr>\n");
        }

        html.Append("</table>\n");
    }

    private static void WriteSpans(StringBuilder html, IReadOnlyList<Span> spans)
    {
        foreach (var span in spans)
        {
            if (span.Image is not null)
            {
                html.Append("<img alt=\"\" src=\"").Append(span.Image).Append("\">");
                continue;
            }

            if (span.Note > 0)
            {
                html.Append("<sup>").Append(span.Plain).Append("</sup>");
                continue;
            }

            var text = WebUtility.HtmlEncode(span.Text).Replace("\n", "<br>", StringComparison.Ordinal);
            text = span.Bold ? "<strong>" + text + "</strong>" : text;
            text = span.Italic ? "<em>" + text + "</em>" : text;
            html.Append(span.Link is null ? text : $"<a href=\"{WebUtility.HtmlEncode(span.Link)}\">{text}</a>");
        }
    }

    private static string Marker(TextBlock p, string bullet) => p.ListLevel < 0
        ? string.Empty
        : new string(' ', p.ListLevel * 4) + (p.Number is { } n ? string.Create(CultureInfo.InvariantCulture, $"{n}. ") : bullet);

    private static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();

    private static bool IsOn(OnOffType? value) => value is not null && (value.Val is null || value.Val.Value);

    /// <summary>Joins neighbours that look the same: Word splits even single words over several runs.</summary>
    private static List<Span> Merge(List<Span> spans)
    {
        var merged = new List<Span>();
        foreach (var span in spans)
        {
            if (merged.Count > 0 && merged[^1] is { IsText: true } last && span.IsText
                && last.Bold == span.Bold && last.Italic == span.Italic && last.Link == span.Link)
            {
                merged[^1] = last with { Text = last.Text + span.Text };
            }
            else
            {
                merged.Add(span);
            }
        }

        return merged;
    }

    private static int Heading(ParagraphProperties? properties, List<Style> chain)
    {
        var outline = properties?.OutlineLevel?.Val?.Value
            ?? chain.Select(s => s.StyleParagraphProperties?.OutlineLevel?.Val?.Value).FirstOrDefault(v => v is not null);
        return outline is >= 0 and < 9 ? Math.Min(outline.Value + 1, 6)
            : chain.Any(s => string.Equals(s.StyleName?.Val?.Value, "Title", StringComparison.OrdinalIgnoreCase)) ? 1
            : 0;
    }

    private void ReadBlocks(OpenXmlElement? parent, List<Block> into)
    {
        if (parent is null)
        {
            return;
        }

        foreach (var child in parent.ChildElements)
        {
            switch (child)
            {
                case W.Paragraph p:
                    ReadParagraph(p, into);
                    break;
                case W.Table t:
                    var rows = t.Descendants<TableRow>()
                        .Where(r => r.Ancestors<W.Table>().First() == t)
                        .Select(r => (IReadOnlyList<IReadOnlyList<Block>>)[.. r.Descendants<TableCell>().Where(c => c.Ancestors<TableRow>().First() == r).Select(ReadCell)])
                        .Where(r => r.Count > 0)
                        .ToList();
                    if (rows.Count > 0)
                    {
                        into.Add(new TableBlock(rows));
                    }

                    break;
                case SdtBlock sdt: // content controls, e.g. a table of contents
                    ReadBlocks(sdt.SdtContentBlock, into);
                    break;
                case CustomXmlBlock:
                    ReadBlocks(child, into);
                    break;
            }
        }
    }

    private List<Block> ReadCell(TableCell cell)
    {
        var blocks = new List<Block>();
        ReadBlocks(cell, blocks);
        return blocks;
    }

    private void ReadParagraph(W.Paragraph paragraph, List<Block> into)
    {
        var spans = new List<Span>();
        var boxes = new List<Block>();
        ReadInline(paragraph, spans, boxes, link: null);

        var properties = paragraph.ParagraphProperties;
        var chain = StyleChain(properties?.ParagraphStyleId?.Val?.Value).ToList();
        var numbering = properties?.NumberingProperties
            ?? chain.Select(s => s.StyleParagraphProperties?.NumberingProperties).FirstOrDefault(n => n is not null);
        var heading = Heading(properties, chain);
        var (level, number) = spans.Count > 0 && heading == 0 ? ListItem(numbering) : (-1, null);
        into.Add(new TextBlock(Merge(spans), heading, level, number));
        into.AddRange(boxes);
    }

    private void ReadInline(OpenXmlElement parent, List<Span> spans, List<Block> boxes, string? link)
    {
        foreach (var child in parent.ChildElements)
        {
            switch (child)
            {
                case Run run:
                    ReadRun(run, spans, boxes, link);
                    break;
                case Hyperlink h:
                    var target = h.Id?.Value is { } id ? _main.HyperlinkRelationships.FirstOrDefault(r => r.Id == id)?.Uri.OriginalString : null;
                    ReadInline(h, spans, boxes, target);
                    break;
                case DeletedRun or MoveFromRun or ParagraphProperties: // tracked deletions are not part of the text
                    break;
                default: // tracked insertions, content controls, smart tags, …
                    ReadInline(child, spans, boxes, link);
                    break;
            }
        }
    }

    private void ReadRun(Run run, List<Span> spans, List<Block> boxes, string? link)
    {
        if (IsOn(run.RunProperties?.Vanish))
        {
            return;
        }

        var look = new Span(string.Empty, IsOn(run.RunProperties?.Bold), IsOn(run.RunProperties?.Italic), link);
        foreach (var child in run.ChildElements)
        {
            switch (child)
            {
                case Text t:
                    spans.Add(look with { Text = t.Text });
                    break;
                case TabChar:
                    spans.Add(look with { Text = "\t" });
                    break;
                case Break b when b.Type is null || b.Type.Value == BreakValues.TextWrapping:
                case CarriageReturn:
                    spans.Add(look with { Text = "\n" });
                    break;
                case NoBreakHyphen:
                    spans.Add(look with { Text = "-" });
                    break;
                case FootnoteReference reference:
                    AddNote(_main.FootnotesPart?.Footnotes?.Elements<W.Footnote>().FirstOrDefault(f => f.Id?.Value == reference.Id?.Value), spans);
                    break;
                case EndnoteReference reference:
                    AddNote(_main.EndnotesPart?.Endnotes?.Elements<W.Endnote>().FirstOrDefault(f => f.Id?.Value == reference.Id?.Value), spans);
                    break;
                case AlternateContent alternate: // the fallback repeats the first choice for old versions of Word
                    ReadDrawing(alternate.GetFirstChild<AlternateContentChoice>(), spans, boxes);
                    break;
                case Drawing or Picture:
                    ReadDrawing(child, spans, boxes);
                    break;
            }
        }
    }

    private void AddNote(OpenXmlElement? note, List<Span> spans)
    {
        var text = note?.InnerText.Trim();
        if (!string.IsNullOrEmpty(text))
        {
            _notes.Add(text);
            spans.Add(new Span(string.Empty, Note: _notes.Count));
        }
    }

    private void ReadDrawing(OpenXmlElement? drawing, List<Span> spans, List<Block> boxes)
    {
        if (drawing is null)
        {
            return;
        }

        foreach (var blip in drawing.Descendants<A.Blip>())
        {
            if (blip.Embed?.Value is { } id && _main.TryGetPartById(id, out var part) && part is ImagePart
                && part.ContentType is "image/png" or "image/jpeg" or "image/gif")
            {
                using var stream = part.GetStream();
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                spans.Add(new Span(string.Empty, Image: $"data:{part.ContentType};base64,{Convert.ToBase64String(memory.ToArray())}"));
            }
        }

        foreach (var box in drawing.Descendants<TextBoxContent>())
        {
            ReadBlocks(box, boxes);
        }
    }

    private IEnumerable<Style> StyleChain(string? id)
    {
        for (var depth = 0; depth < 20 && id is not null && _styles.TryGetValue(id, out var style); depth++)
        {
            yield return style;
            id = style.BasedOn?.Val?.Value;
        }
    }

    private (int Level, int? Number) ListItem(NumberingProperties? properties)
    {
        if (properties?.NumberingId?.Val?.Value is not (> 0 and var list))
        {
            return (-1, null);
        }

        var level = Math.Clamp(properties.NumberingLevelReference?.Val?.Value ?? 0, 0, 8);

        // A new item starts the levels below it again.
        foreach (var deeper in _counters.Keys.Where(k => k.List == list && k.Level > level).ToList())
        {
            _counters.Remove(deeper);
        }

        var numbering = _main.NumberingDefinitionsPart?.Numbering;
        var abstractId = numbering?.Elements<NumberingInstance>().FirstOrDefault(n => n.NumberID?.Value == list)?.AbstractNumId?.Val?.Value;
        var definition = numbering?.Elements<AbstractNum>().FirstOrDefault(a => a.AbstractNumberId?.Value == abstractId)
            ?.Elements<Level>().FirstOrDefault(l => l.LevelIndex?.Value == level);
        var format = definition?.NumberingFormat?.Val;
        if (format is null || format.Value == NumberFormatValues.Bullet)
        {
            return (level, null);
        }

        if (format.Value == NumberFormatValues.None)
        {
            return (-1, null);
        }

        var number = _counters.TryGetValue((list, level), out var last) ? last + 1 : definition?.StartNumberingValue?.Val?.Value ?? 1;
        _counters[(list, level)] = number;
        return (level, number);
    }
}
