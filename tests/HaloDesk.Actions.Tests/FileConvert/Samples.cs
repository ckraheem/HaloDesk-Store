using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using HaloDesk.Actions.FileConvert.Documents;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace HaloDesk.Actions.Tests.FileConvert;

/// <summary>Writes small documents for the tests.</summary>
internal static class Samples
{
    public static string Pdf(string path, int pages)
    {
        using var document = PdfFiles.Create();
        for (var i = 0; i < pages; i++)
        {
            using var graphics = XGraphics.FromPdfPage(document.AddPage());
            graphics.DrawString($"{Path.GetFileName(path)} page {i + 1}", new XFont("Arial", 12), XBrushes.Black, 40, 60);
        }

        PdfFiles.Save(document, path);
        return path;
    }

    public static int PageCount(string path)
    {
        using var document = PdfFiles.Open(path, PdfDocumentOpenMode.Import);
        return document.PageCount;
    }

    public static string Word(string path, params OpenXmlElement[] content)
    {
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        main.Document = new Document(new Body(content));

        main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(
            new W.Style(new StyleName { Val = "heading 2" }, new StyleParagraphProperties(new OutlineLevel { Val = 1 }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "Heading2",
            });
        main.AddNewPart<NumberingDefinitionsPart>().Numbering = new Numbering(
            new AbstractNum(
                new Level(new StartNumberingValue { Val = 1 }, new W.NumberingFormat { Val = NumberFormatValues.Bullet }, new LevelText { Val = "-" }) { LevelIndex = 0 },
                new Level(new StartNumberingValue { Val = 1 }, new W.NumberingFormat { Val = NumberFormatValues.Decimal }, new LevelText { Val = "%2." }) { LevelIndex = 1 })
            { AbstractNumberId = 1 },
            new NumberingInstance(new AbstractNumId { Val = 1 }) { NumberID = 1 });
        main.AddHyperlinkRelationship(new Uri("https://example.com/a?b=1"), isExternal: true, "link1");
        return path;
    }

    public static W.Paragraph Text(string text) => new(Run(text));

    public static W.Run Run(string text, bool bold = false, bool italic = false)
    {
        var properties = new W.RunProperties();
        if (bold)
        {
            properties.Append(new W.Bold());
        }

        if (italic)
        {
            properties.Append(new W.Italic());
        }

        return new W.Run(properties, new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    public static W.Paragraph Item(string text, int level) => new(
        new ParagraphProperties(new NumberingProperties(new NumberingLevelReference { Val = level }, new NumberingId { Val = 1 })),
        Run(text));

    /// <summary>Writes a workbook. Cells are text, numbers or (value, number format) pairs.</summary>
    public static string Excel(string path, params (string Name, object?[][] Rows)[] sheets)
    {
        using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var book = document.AddWorkbookPart();
        book.Workbook = new Workbook(new S.Sheets());
        var formats = sheets.SelectMany(s => s.Rows).SelectMany(r => r).OfType<(double, string)>().Select(c => c.Item2).Distinct().ToList();
        book.AddNewPart<WorkbookStylesPart>().Stylesheet = new Stylesheet(
            new NumberingFormats(formats.Select((f, i) => new S.NumberingFormat { NumberFormatId = (uint)(200 + i), FormatCode = f })) { Count = (uint)Math.Max(1, formats.Count) },
            new S.Fonts(new S.Font()),
            new Fills(new Fill()),
            new Borders(new S.Border()),
            new CellStyleFormats(new CellFormat()),
            new CellFormats(new[] { new CellFormat() }.Concat(formats.Select((_, i) => new CellFormat { NumberFormatId = (uint)(200 + i), ApplyNumberFormat = true }))));
        if (formats.Count == 0)
        {
            book.WorkbookStylesPart!.Stylesheet!.NumberingFormats!.Remove();
        }

        for (var i = 0; i < sheets.Length; i++)
        {
            var part = book.AddNewPart<WorksheetPart>();
            part.Worksheet = new Worksheet(new SheetData(sheets[i].Rows.Select((row, r) => new Row(row.Select((value, c) => Cell(value, $"{(char)('A' + c)}{r + 1}", formats)).Where(c => c is not null)!) { RowIndex = (uint)(r + 1) })));
            book.Workbook.Sheets!.Append(new Sheet { Id = book.GetIdOfPart(part), SheetId = (uint)(i + 1), Name = sheets[i].Name });
        }

        return path;
    }

    /// <summary>Writes a presentation with one text box per slide.</summary>
    public static string PowerPoint(string path, params string[] slides)
    {
        using var document = PresentationDocument.Create(path, PresentationDocumentType.Presentation);
        var main = document.AddPresentationPart();
        main.Presentation = new Presentation(new SlideMasterIdList(), new SlideIdList(), new SlideSize { Cx = 12192000, Cy = 6858000 }, new NotesSize { Cx = 6858000, Cy = 9144000 });

        var master = main.AddNewPart<SlideMasterPart>("master");
        var layout = master.AddNewPart<SlideLayoutPart>("layout");
        layout.SlideLayout = new SlideLayout(new CommonSlideData(Tree()), new P.ColorMapOverride(new A.MasterColorMapping()));
        layout.AddPart(master, "master");
        master.AddNewPart<ThemePart>("theme").Theme = Theme();
        master.SlideMaster = new SlideMaster(
            new CommonSlideData(Tree()),
            new P.ColorMap
            {
                Background1 = A.ColorSchemeIndexValues.Light1, Text1 = A.ColorSchemeIndexValues.Dark1, Background2 = A.ColorSchemeIndexValues.Light2, Text2 = A.ColorSchemeIndexValues.Dark2,
                Accent1 = A.ColorSchemeIndexValues.Accent1, Accent2 = A.ColorSchemeIndexValues.Accent2, Accent3 = A.ColorSchemeIndexValues.Accent3, Accent4 = A.ColorSchemeIndexValues.Accent4,
                Accent5 = A.ColorSchemeIndexValues.Accent5, Accent6 = A.ColorSchemeIndexValues.Accent6, Hyperlink = A.ColorSchemeIndexValues.Hyperlink, FollowedHyperlink = A.ColorSchemeIndexValues.FollowedHyperlink,
            },
            new SlideLayoutIdList(new SlideLayoutId { Id = 2147483649, RelationshipId = "layout" }));
        main.AddPart(master.ThemePart!, "theme");
        main.Presentation.SlideMasterIdList!.Append(new SlideMasterId { Id = 2147483648, RelationshipId = "master" });

        for (var i = 0; i < slides.Length; i++)
        {
            var part = main.AddNewPart<SlidePart>($"slide{i + 1}");
            part.Slide = new Slide(
                new CommonSlideData(Tree(new P.Shape(
                    new P.NonVisualShapeProperties(new P.NonVisualDrawingProperties { Id = 2, Name = "Text" }, new P.NonVisualShapeDrawingProperties(), new ApplicationNonVisualDrawingProperties()),
                    new P.ShapeProperties(
                        new A.Transform2D(new A.Offset { X = 1000000, Y = 1000000 }, new A.Extents { Cx = 6000000, Cy = 1000000 }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }),
                    new P.TextBody(new A.BodyProperties(), new A.ListStyle(), new A.Paragraph(new A.Run(new A.RunProperties { Language = "en-US", FontSize = 4000 }, new A.Text(slides[i]))))))),
                new P.ColorMapOverride(new A.MasterColorMapping()));
            part.AddPart(layout, "layout");
            main.Presentation.SlideIdList!.Append(new SlideId { Id = (uint)(256 + i), RelationshipId = $"slide{i + 1}" });
        }

        return path;
    }

    private static Cell? Cell(object? value, string reference, List<string> formats) => value switch
    {
        null => null,
        string s => new Cell(new InlineString(new S.Text(s))) { CellReference = reference, DataType = CellValues.InlineString },
        bool b => new Cell(new CellValue(b ? "1" : "0")) { CellReference = reference, DataType = CellValues.Boolean },
        ValueTuple<double, string> f => new Cell(new CellValue(f.Item1)) { CellReference = reference, StyleIndex = (uint)(formats.IndexOf(f.Item2) + 1) },
        IConvertible n => new Cell(new CellValue(n.ToDouble(null))) { CellReference = reference },
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static ShapeTree Tree(params OpenXmlElement[] shapes)
    {
        var tree = new ShapeTree(
            new P.NonVisualGroupShapeProperties(new P.NonVisualDrawingProperties { Id = 1, Name = string.Empty }, new P.NonVisualGroupShapeDrawingProperties(), new ApplicationNonVisualDrawingProperties()),
            new GroupShapeProperties(new A.TransformGroup()));
        tree.Append(shapes);
        return tree;
    }

    private static A.Theme Theme()
    {
        static A.RgbColorModelHex Hex(string value) => new() { Val = value };
        static A.SolidFill Fill() => new(new A.SchemeColor { Val = A.SchemeColorValues.PhColor });
        static A.EffectStyle Effect() => new(new A.EffectList());
        static A.FontCollectionType Fill2(A.FontCollectionType fonts)
        {
            fonts.Append(new A.LatinFont { Typeface = "Calibri" }, new A.EastAsianFont { Typeface = string.Empty }, new A.ComplexScriptFont { Typeface = string.Empty });
            return fonts;
        }

        return new A.Theme(new A.ThemeElements(
            new A.ColorScheme(
                new A.Dark1Color(Hex("000000")), new A.Light1Color(Hex("FFFFFF")), new A.Dark2Color(Hex("1F497D")), new A.Light2Color(Hex("EEECE1")),
                new A.Accent1Color(Hex("4F81BD")), new A.Accent2Color(Hex("C0504D")), new A.Accent3Color(Hex("9BBB59")), new A.Accent4Color(Hex("8064A2")),
                new A.Accent5Color(Hex("4BACC6")), new A.Accent6Color(Hex("F79646")), new A.Hyperlink(Hex("0000FF")), new A.FollowedHyperlinkColor(Hex("800080")))
            { Name = "Test" },
            new A.FontScheme(Fill2(new A.MajorFont()), Fill2(new A.MinorFont())) { Name = "Test" },
            new A.FormatScheme(
                new A.FillStyleList(Fill(), Fill(), Fill()),
                new A.LineStyleList(new A.Outline(Fill()), new A.Outline(Fill()), new A.Outline(Fill())),
                new A.EffectStyleList(Effect(), Effect(), Effect()),
                new A.BackgroundFillStyleList(Fill(), Fill(), Fill()))
            { Name = "Test" }))
        { Name = "Test" };
    }
}
