using HaloDesk.Actions.FileConvert.Documents;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.FileConvert;

public sealed class DocumentConversionTests : ConversionTestBase
{
    [Fact]
    public async Task Merge_combines_pdfs_in_name_order()
    {
        var b = CreatePdf("b.pdf", 2);
        var a = CreatePdf("a.pdf", 1);

        var result = await new PdfMergeAction(Toast).ExecuteAsync(Selection(b, a), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        result.OutputPath.Should().Be(PathIn("a (merged).pdf"));
        PageCount(result.OutputPath!).Should().Be(3);
    }

    [Fact]
    public void Merge_needs_two_or_more_pdfs()
    {
        var action = new PdfMergeAction(Toast);

        action.CanExecute(Selection(@"C:\a.pdf")).Should().BeFalse();
        action.CanExecute(Selection(@"C:\a.pdf", @"C:\b.docx")).Should().BeFalse();
        action.CanExecute(Selection(@"C:\a.pdf", @"C:\b.PDF")).Should().BeTrue();
    }

    [Fact]
    public async Task Split_writes_one_file_per_page()
    {
        var source = CreatePdf("book.pdf", 3);

        var result = await new PdfSplitAction(Toast).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        result.Message.Should().Contain("3 files");
        for (var page = 1; page <= 3; page++)
        {
            PageCount(PathIn($"book (page {page}).pdf")).Should().Be(1);
        }
    }

    [Fact]
    public async Task Broken_pdf_fails_and_leaves_no_partial_pages()
    {
        var source = PathIn("broken.pdf");
        File.WriteAllText(source, "%PDF-1.4 garbage");

        var result = await new PdfSplitAction(Toast).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        Directory.GetFiles(Dir, "broken (page*").Should().BeEmpty();
    }

    [Fact]
    public void To_pdf_accepts_office_files_mixed_with_pdfs_but_converts_only_office_files()
    {
        var action = new OfficeToPdfAction(Toast, Substitute.For<IOfficeApps>());

        action.CanExecute(Selection(@"C:\a.docx", @"C:\b.pdf")).Should().BeTrue();
        action.CanExecute(Selection(@"C:\b.pdf")).Should().BeFalse();
        action.CanExecute(Selection(@"C:\a.docx", @"C:\b.png")).Should().BeFalse();
    }

    [Fact]
    public async Task Password_protected_pdf_is_reported_as_such()
    {
        var source = PathIn("secret.pdf");
        using (var document = PdfFiles.Create())
        {
            document.AddPage();
            document.SecuritySettings.UserPassword = "test";
            PdfFiles.Save(document, source);
        }

        var result = await new PdfMergeAction(Toast).ExecuteAsync(Selection(source, CreatePdf("b.pdf", 1)), Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("password");
        File.Exists(PathIn("b (merged).pdf")).Should().BeFalse();
    }

    private static int PageCount(string path) => Samples.PageCount(path);

    private string CreatePdf(string name, int pages) => Samples.Pdf(PathIn(name), pages);
}
