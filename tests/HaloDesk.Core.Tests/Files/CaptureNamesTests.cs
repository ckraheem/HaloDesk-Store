using HaloDesk.Core.Files;

namespace HaloDesk.Core.Tests.Files;

public sealed class CaptureNamesTests : IDisposable
{
    private static readonly DateTime Taken = new(2026, 10, 22, 14, 30, 5, DateTimeKind.Local);
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-snap-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(".png", 1, "HaloDesk 2026-10-22 143005.png")]
    [InlineData("PNG", 1, "HaloDesk 2026-10-22 143005.png")]
    [InlineData(".jpg", 2, "HaloDesk 2026-10-22 143005 (2).jpg")]
    [InlineData(".png", 13, "HaloDesk 2026-10-22 143005 (13).png")]
    public void File_names_follow_the_pattern(string ext, int attempt, string expected) =>
        CaptureNames.FileName(Taken, ext, attempt).Should().Be(expected);

    [Fact]
    public void Next_skips_taken_names()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"C:\shots\HaloDesk 2026-10-22 143005.png",
            @"C:\shots\HaloDesk 2026-10-22 143005 (2).png",
        };

        CaptureNames.Next(@"C:\shots", Taken, ".png", taken.Contains).Should().Be(@"C:\shots\HaloDesk 2026-10-22 143005 (3).png");
    }

    [Fact]
    public void Reserve_creates_the_folder_and_never_reuses_a_name()
    {
        var folder = Path.Combine(_dir, "new", "nested");
        File.Exists(folder).Should().BeFalse();

        var first = CaptureNames.Reserve(folder, Taken, ".png");
        File.WriteAllText(first, "keep me");
        var second = CaptureNames.Reserve(folder, Taken, ".png");
        var third = CaptureNames.Reserve(folder, Taken, ".png");

        Path.GetFileName(first).Should().Be("HaloDesk 2026-10-22 143005.png");
        Path.GetFileName(second).Should().Be("HaloDesk 2026-10-22 143005 (2).png");
        Path.GetFileName(third).Should().Be("HaloDesk 2026-10-22 143005 (3).png");
        File.ReadAllText(first).Should().Be("keep me");
    }

    [Fact]
    public void Reserve_is_safe_when_called_in_parallel()
    {
        var paths = Enumerable.Range(0, 16).AsParallel().Select(_ => CaptureNames.Reserve(_dir, Taken, ".png")).ToList();

        paths.Should().OnlyHaveUniqueItems();
        Directory.GetFiles(_dir).Should().HaveCount(16);
    }

    [Fact]
    public void Empty_folder_setting_means_pictures_halodesk()
    {
        CaptureNames.ResolveFolder("", @"C:\Users\me\Pictures").Should().Be(@"C:\Users\me\Pictures\HaloDesk");
        CaptureNames.ResolveFolder("   ", @"C:\Users\me\Pictures").Should().Be(@"C:\Users\me\Pictures\HaloDesk");
        CaptureNames.ResolveFolder(null, @"C:\Users\me\Pictures").Should().Be(@"C:\Users\me\Pictures\HaloDesk");
    }

    [Fact]
    public void Folder_setting_expands_environment_variables()
    {
        var expected = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!, "Shots");

        CaptureNames.ResolveFolder(@"%USERPROFILE%\Shots", @"C:\ignored").Should().Be(expected);
    }
}
