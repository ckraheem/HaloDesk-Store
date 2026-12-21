using HaloDesk.Actions.FileConvert.Documents;
using HaloDesk.Platform.Windows.Office;
using ImageMagick;

namespace HaloDesk.Actions.Tests.FileConvert;

/// <summary>Conversions with the real office suite. Skipped where none is installed (e.g. on the build server).</summary>
public sealed class OfficeAppsTests : ConversionTestBase
{
    [Fact]
    public async Task Office_files_become_pdf_and_stay_unchanged()
    {
        using var office = Office(OfficeKind.Word, OfficeKind.Excel, OfficeKind.PowerPoint);
        var word = Samples.Word(PathIn("letter.docx"), Samples.Text("Hello from HaloDesk"));
        var excel = Samples.Excel(PathIn("numbers.xlsx"), ("Sheet1", [["Total", 42]]));
        var slides = Samples.PowerPoint(PathIn("deck.pptx"), "Slide one", "Slide two");
        var before = new[] { word, excel, slides }.Select(Sha).ToList();

        var result = await new OfficeToPdfAction(Toast, office).ExecuteAsync(Selection(word, excel, slides), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        Samples.PageCount(PathIn("letter (converted).pdf")).Should().Be(1);
        Samples.PageCount(PathIn("numbers (converted).pdf")).Should().Be(1);
        Samples.PageCount(PathIn("deck (converted).pdf")).Should().Be(2);
        new[] { word, excel, slides }.Select(Sha).Should().Equal(before);
        Directory.GetFileSystemEntries(PathIn("work")).Should().BeEmpty();

        var text = await new PdfToTextAction(Toast).ExecuteAsync(Selection(PathIn("letter (converted).pdf")), Args(), TestContext.Current.CancellationToken);
        text.Success.Should().BeTrue(text.Message);
        File.ReadAllText(PathIn("letter (converted) (text).txt")).Should().Contain("Hello from HaloDesk");
    }

    [Fact]
    public async Task Word_formats_go_there_and_back()
    {
        using var office = Office(OfficeKind.Word);
        var source = Samples.Word(PathIn("notes.docx"), Samples.Text("Quarterly numbers"));
        foreach (var format in new[] { "doc", "rtf", "odt" })
        {
            var there = await new WordConvertAction(Toast, office).ExecuteAsync(Selection(source), Args(("format", format)), TestContext.Current.CancellationToken);
            there.Success.Should().BeTrue(there.Message);

            // Reading the old format again also proves its content.
            var back = await new WordConvertAction(Toast, office).ExecuteAsync(Selection(PathIn($"notes (converted).{format}")), Args(("format", "txt")), TestContext.Current.CancellationToken);
            back.Success.Should().BeTrue(back.Message);
            File.ReadAllText(back.OutputPath!).Should().Contain("Quarterly numbers");
        }
    }

    [Fact]
    public async Task Slides_become_one_png_each()
    {
        using var office = Office(OfficeKind.PowerPoint);
        var source = Samples.PowerPoint(PathIn("deck.pptx"), "One", "Two");

        var result = await new SlidesToImagesAction(Toast, office).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var first = new MagickImage(PathIn("deck (slide 1).png"));
        first.Width.Should().Be(1920u);
        first.Height.Should().Be(1080u);
        File.Exists(PathIn("deck (slide 2).png")).Should().BeTrue();
    }

    [Fact]
    public async Task Pdf_pages_are_drawn_by_windows()
    {
        var pdf = Samples.Pdf(PathIn("two.pdf"), 2);
        var folder = Directory.CreateDirectory(PathIn("pages")).FullName;
        var pages = new List<int>();

        await OfficeApps.DrawPagesAsync(pdf, folder, (number, png) => { pages.Add(number); new FileInfo(png).Length.Should().BeGreaterThan(1000); }, TestContext.Current.CancellationToken);

        pages.Should().Equal(1, 2);
    }

    [Fact]
    public void LibreOffice_runs_without_a_window_and_with_its_own_profile() =>
        LibreOffice.Arguments(@"C:\My files\a.docx", "pdf", @"C:\work dir\profile", @"C:\work dir\out").Should().Equal(
            "-env:UserInstallation=file:///C:/work%20dir/profile", "--headless", "--norestore", "--nolockcheck", "--nodefault",
            "--convert-to", "pdf", "--outdir", @"C:\work dir\out", @"C:\My files\a.docx");

    private OfficeApps Office(params OfficeKind[] needed)
    {
        Assert.SkipUnless(needed.All(MicrosoftOffice.IsInstalled), "Microsoft Office is not installed.");
        return new OfficeApps(PathIn("work"));
    }
}
