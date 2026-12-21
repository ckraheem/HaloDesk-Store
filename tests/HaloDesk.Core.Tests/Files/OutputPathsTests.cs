using HaloDesk.Core.Files;

namespace HaloDesk.Core.Tests.Files;

public sealed class OutputPathsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-out-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(@"C:\pics\photo.webp", "png", "converted", 1, @"C:\pics\photo (converted).png")]
    [InlineData(@"C:\pics\photo.webp", ".PNG", "converted", 2, @"C:\pics\photo (converted 2).png")]
    [InlineData(@"C:\pics\report.final.docx", ".pdf", "converted", 1, @"C:\pics\report.final (converted).pdf")]
    [InlineData(@"C:\pics\a.pdf", ".pdf", "page 3", 1, @"C:\pics\a (page 3).pdf")]
    [InlineData(@"C:\pics\photo.jpg", ".jpg", "half size", 12, @"C:\pics\photo (half size 12).jpg")]
    public void Candidate_names_follow_the_pattern(string source, string ext, string suffix, int attempt, string expected) =>
        OutputPaths.Candidate(source, ext, suffix, attempt).Should().Be(expected);

    [Fact]
    public void Next_skips_taken_names()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"C:\p\photo (converted).png",
            @"C:\p\photo (converted 2).png",
        };

        OutputPaths.Next(@"C:\p\photo.webp", ".png", "converted", taken.Contains).Should().Be(@"C:\p\photo (converted 3).png");
    }

    [Fact]
    public void Next_never_returns_the_source_itself()
    {
        // Converting "x (converted).png" to PNG with the same suffix would otherwise be "x (converted) (converted).png" — fine —
        // but a source that already has the candidate's exact name must be skipped.
        const string source = @"C:\p\x (converted).png";

        OutputPaths.Next(@"C:\p\x.png", ".png", "converted", p => false).Should().Be(source);
        OutputPaths.Next(source, ".png", "converted", p => false).Should().Be(@"C:\p\x (converted) (converted).png");
    }

    [Fact]
    public void Reserve_creates_an_empty_file_and_never_touches_existing_files()
    {
        var source = Path.Combine(_dir, "photo.webp");
        File.WriteAllText(source, "source");
        var existing = Path.Combine(_dir, "photo (converted).png");
        File.WriteAllText(existing, "someone else's file");

        var reserved = OutputPaths.Reserve(source, ".png");

        reserved.Should().Be(Path.Combine(_dir, "photo (converted 2).png"));
        new FileInfo(reserved).Length.Should().Be(0);
        File.ReadAllText(existing).Should().Be("someone else's file");
        File.ReadAllText(source).Should().Be("source");
    }

    [Fact]
    public void Reserve_never_returns_the_source_when_it_has_the_output_name()
    {
        var source = Path.Combine(_dir, "photo (converted).png");
        File.WriteAllText(source, "source");

        var reserved = OutputPaths.Reserve(Path.Combine(_dir, "photo.png"), ".png");

        reserved.Should().NotBe(source);
        File.ReadAllText(source).Should().Be("source");
    }

    [Fact]
    public async Task Parallel_reservations_get_distinct_names()
    {
        var source = Path.Combine(_dir, "photo.jpg");

        var paths = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Task.Run(() => OutputPaths.Reserve(source, ".png"), TestContext.Current.CancellationToken)));

        paths.Should().OnlyHaveUniqueItems();
        paths.Should().Contain(Path.Combine(_dir, "photo (converted).png"));
        paths.Should().Contain(Path.Combine(_dir, "photo (converted 40).png"));
    }

    [Fact]
    public void Release_deletes_and_tolerates_missing_files()
    {
        var reserved = OutputPaths.Reserve(Path.Combine(_dir, "a.png"), ".jpg");

        OutputPaths.Release(reserved);
        OutputPaths.Release(reserved);
        OutputPaths.Release(null);

        File.Exists(reserved).Should().BeFalse();
    }

    [Theory]
    [InlineData("PNG", ".png")]
    [InlineData(".Jpg", ".jpg")]
    [InlineData(" tiff ", ".tiff")]
    public void Extensions_are_normalized(string input, string expected) => OutputPaths.NormalizeExtension(input).Should().Be(expected);
}
