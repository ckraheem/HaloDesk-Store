using DocumentFormat.OpenXml.Wordprocessing;
using HaloDesk.Actions.FileConvert.Documents;

namespace HaloDesk.Actions.Tests.FileConvert;

/// <summary>What the built-in Word and Excel readers keep.</summary>
public sealed class WordAndSheetTextTests : ConversionTestBase
{
    [Fact]
    public void Markdown_keeps_headings_formatting_links_lists_and_tables()
    {
        var markdown = Report().ToMarkdown().ReplaceLineEndings("\n");

        markdown.Should().Contain("## Results\n");
        markdown.Should().Contain("Sales were **very good** and *stable*, see [the site](<https://example.com/a?b=1>).\n");
        markdown.Should().Contain("- North\n    1. Dubai\n    2. Ajman\n- South\n    1. Aden\n");
        markdown.Should().Contain("| Name | Total\\|net |\n| --- | --- |\n| A | 5 |\n");
        markdown.Should().NotContain("removed").And.NotContain("hidden");
    }

    [Fact]
    public void Html_nests_lists_and_escapes_text()
    {
        var html = Report().ToHtml("R & D").ReplaceLineEndings("\n");

        html.Should().Contain("<title>R &amp; D</title>").And.Contain("<h2>Results</h2>");
        html.Should().Contain("<strong>very good</strong>").And.Contain("<a href=\"https://example.com/a?b=1\">the site</a>");
        html.Should().Contain("<ul>\n<li>North<ol>\n<li>Dubai</li>\n<li>Ajman</li>\n</ol>\n</li>\n<li>South<ol>\n<li>Aden</li>\n</ol>\n</li>\n</ul>");
        html.Should().Contain("<tr><td>A</td><td>5</td></tr>");
    }

    [Fact]
    public void Plain_text_keeps_the_order()
    {
        var text = Report().ToPlainText().ReplaceLineEndings("\n");

        text.Should().Contain("Results\nSales were very good and stable, see the site.\n• North\n    1. Dubai\n");
        text.Should().Contain("Name\tTotal|net\nA\t5\n");
    }

    [Fact]
    public void Cells_show_what_excel_shows()
    {
        var source = Samples.Excel(
            PathIn("cells.xlsx"),
            ("Data", [
                ["Say \"hi\", twice", (0.256, "0.0%"), (46377.0, "yyyy-mm-dd"), (1234.5, "#,##0.00")],
                [true, 3, null, 1.5],
                [null, null, null, null]]));

        var sheet = Sheets.Read(source, TestContext.Current.CancellationToken).Should().ContainSingle().Subject;

        Sheets.ToCsv(sheet).Should().Be("\"Say \"\"hi\"\", twice\",25.6%,2026-12-21,\"1,234.50\"\r\nTRUE,3,,1.5\r\n");
        Sheets.ToMarkdown(sheet).Should().StartWith("| Say \"hi\", twice | 25.6% | 2026-12-21 | 1,234.50 |");
    }

    private WordText Report() => WordText.Read(Samples.Word(
        PathIn("report.docx"),
        new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }), Samples.Run("Results")),
        new Paragraph(
            Samples.Run("Sales were "),
            Samples.Run("very ", bold: true),
            Samples.Run("good", bold: true),
            Samples.Run(" and "),
            Samples.Run("stable", italic: true),
            new DeletedRun(new Run(new DeletedText("removed"))) { Id = "1", Author = "x" },
            new Run(new RunProperties(new Vanish()), new Text("hidden")),
            Samples.Run(", see "),
            new Hyperlink(Samples.Run("the site")) { Id = "link1" },
            Samples.Run(".")),
        Samples.Item("North", 0),
        Samples.Item("Dubai", 1),
        Samples.Item("Ajman", 1),
        Samples.Item("South", 0),
        Samples.Item("Aden", 1),
        new Table(
            new TableRow(new TableCell(Samples.Text("Name")), new TableCell(Samples.Text("Total|net"))),
            new TableRow(new TableCell(Samples.Text("A")), new TableCell(Samples.Text("5")))),
        new Paragraph()));
}
