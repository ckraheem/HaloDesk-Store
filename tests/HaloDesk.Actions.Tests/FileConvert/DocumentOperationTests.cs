using HaloDesk.Actions.FileConvert.Documents;
using HaloDesk.Core.Platform;
using ImageMagick;
using NSubstitute;
using PdfSharp.Pdf.IO;

namespace HaloDesk.Actions.Tests.FileConvert;

public sealed class DocumentOperationTests : ConversionTestBase
{
    private readonly IOfficeApps _office = Substitute.For<IOfficeApps>();

    [Theory]
    [InlineData("txt", ".txt")]
    [InlineData("md", ".md")]
    [InlineData("html", ".html")]
    public async Task Word_text_formats_need_no_office_suite(string format, string extension)
    {
        var source = CreateWord("notes.docx", "Quarterly numbers");
        var before = Sha(source);

        var result = await new WordConvertAction(Toast, _office).ExecuteAsync(Selection(source), Args(("format", format)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        File.ReadAllText(PathIn("notes (converted)" + extension)).Should().Contain("Quarterly numbers");
        Sha(source).Should().Be(before);
        _office.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Old_word_files_become_docx_first_and_leave_nothing_behind()
    {
        var source = PathIn("old.doc");
        await File.WriteAllTextAsync(source, "x", TestContext.Current.CancellationToken);
        var work = Directory.CreateDirectory(PathIn("work")).FullName;
        _office.CreateWorkFolder().Returns(work);
        _office.ConvertAsync(source, Arg.Any<string>(), "docx", Arg.Any<CancellationToken>())
            .Returns(call => { Samples.Word(call.ArgAt<string>(1), Samples.Text("From an old file")); return Task.CompletedTask; });

        var result = await new WordConvertAction(Toast, _office).ExecuteAsync(Selection(source), Args(("format", "md")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        File.ReadAllText(PathIn("old (converted).md")).Should().Contain("From an old file");
        Directory.Exists(work).Should().BeFalse();
    }

    [Fact]
    public async Task A_failed_office_conversion_says_why_and_leaves_no_file()
    {
        var source = CreateWord("a.docx", "x");
        _office.ConvertAsync(source, Arg.Any<string>(), "pdf", Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("needs LibreOffice")));

        var result = await new OfficeToPdfAction(Toast, _office).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("needs LibreOffice");
        File.Exists(PathIn("a (converted).pdf")).Should().BeFalse();
    }

    [Fact]
    public async Task Word_rejects_unknown_formats_and_its_own_format()
    {
        var source = CreateWord("a.docx", "x");

        (await new WordConvertAction(Toast, _office).ExecuteAsync(Selection(source), Args(("format", "pdfx")), TestContext.Current.CancellationToken))
            .Message.Should().Contain("format");
        (await new WordConvertAction(Toast, _office).ExecuteAsync(Selection(source), Args(("format", "docx")), TestContext.Current.CancellationToken))
            .Success.Should().BeFalse();
    }

    [Fact]
    public async Task Excel_to_csv_writes_one_file_per_sheet()
    {
        var source = Samples.Excel(
            PathIn("report.xlsx"),
            ("Sales", [["Region", 42]]),
            ("Costs_2026", [["Rent"]]));

        var result = await new ExcelConvertAction(Toast, _office).ExecuteAsync(Selection(source), Args(("format", "csv")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        File.ReadAllText(PathIn("report (Sales).csv")).Should().Contain("Region,42");
        File.ReadAllText(PathIn("report (Costs_2026).csv")).Should().Contain("Rent");
    }

    [Fact]
    public void Single_sheet_outputs_are_just_converted() =>
        ExcelConvertAction.SheetSuffix("Sheet1", 1).Should().Be("converted");

    [Fact]
    public async Task Pdf_rotate_turns_every_page_and_keeps_the_source()
    {
        var source = CreatePdf("scan.pdf", 2);
        var before = Sha(source);

        var result = await new PdfRotateAction(Toast).ExecuteAsync(Selection(source), Args(("degrees", "90")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var rotated = PdfFiles.Open(PathIn("scan (rotated).pdf"), PdfDocumentOpenMode.Import);
        rotated.Pages.Cast<PdfSharp.Pdf.PdfPage>().Should().OnlyContain(p => p.Rotate == 90);
        Sha(source).Should().Be(before);
    }

    [Theory]
    [InlineData(0, 90, 90)]
    [InlineData(270, 90, 0)]
    [InlineData(90, 270, 0)]
    [InlineData(180, 180, 0)]
    [InlineData(-90, 90, 0)]
    [InlineData(-90, 180, 90)]
    public void Rotation_adds_up(int current, int degrees, int expected) =>
        PdfRotateAction.Add(current, degrees).Should().Be(expected);

    [Fact]
    public async Task Pdf_rotate_rejects_odd_angles()
    {
        var source = CreatePdf("scan.pdf", 1);

        var result = await new PdfRotateAction(Toast).ExecuteAsync(Selection(source), Args(("degrees", "45")), TestContext.Current.CancellationToken);

        result.Message.Should().Contain("degrees");
    }

    [Fact]
    public async Task Page_numbers_and_text_extraction()
    {
        var source = CreatePdf("book.pdf", 3);

        (await new PdfPageNumbersAction(Toast).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken)).Success.Should().BeTrue();
        (await new PdfToTextAction(Toast).ExecuteAsync(Selection(PathIn("book (numbered).pdf")), Args(), TestContext.Current.CancellationToken)).Success.Should().BeTrue();

        var text = File.ReadAllText(PathIn("book (numbered) (text).txt"));
        text.Should().Contain("book.pdf page 2").And.Contain("Page 3 of 3");
    }

    [Fact]
    public async Task Images_combine_into_one_pdf_in_name_order()
    {
        var b = CreateImage("b.png", 300, 200);
        var a = CreateImage("a.webp", 100, 400);

        var result = await new ImagesToPdfAction(Toast).ExecuteAsync(Selection(b, a), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var pdf = PdfFiles.Open(PathIn("a (combined).pdf"), PdfDocumentOpenMode.Import);
        pdf.PageCount.Should().Be(2);
        pdf.Pages[0].Width.Point.Should().BeApproximately(75, 0.5); // a.webp comes first, at 0.75 pt per pixel
        pdf.Pages[0].Height.Point.Should().BeApproximately(300, 0.5);
    }

    private string CreateWord(string name, string text) => Samples.Word(PathIn(name), Samples.Text(text));

    private string CreatePdf(string name, int pages) => Samples.Pdf(PathIn(name), pages);

    private string CreateImage(string name, uint width, uint height)
    {
        var path = PathIn(name);
        using var image = new MagickImage(MagickColors.SteelBlue, width, height);
        image.Write(path);
        return path;
    }
}
