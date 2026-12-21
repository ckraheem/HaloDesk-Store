using HaloDesk.Core.Files;
using HaloDesk.Core.Presets;

namespace HaloDesk.Core.Tests.Files;

public sealed class PresetNamingTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 10, 23);
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-preset-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(null, @"photo (Web JPG)")]
    [InlineData("{name}", "photo")]
    [InlineData("{date} {name} {FORMAT}", "2026-10-23 photo JPG")]
    [InlineData("{preset}-{name}", "Web JPG-photo")]
    [InlineData("  ", "photo (Web JPG)")]
    public void Base_name_fills_the_tokens(string? pattern, string expected)
    {
        var preset = new ConversionPreset { Name = "Web JPG", Format = "jpg", FileName = pattern };

        PresetNaming.BaseName(@"C:\pics\photo.heic", preset, Day).Should().Be(expected);
    }

    [Fact]
    public void Base_name_never_contains_characters_windows_refuses()
    {
        var preset = new ConversionPreset { Name = "A", Format = "png", FileName = "{name}." };

        PresetNaming.BaseName(@"C:\pics\a.png", preset, Day).Should().Be("a");
    }

    [Fact]
    public void Output_folder_is_next_to_the_source_a_subfolder_or_a_full_path()
    {
        var source = @"C:\pics\photo.png";
        var plain = new ConversionPreset { Name = "A" };

        PresetNaming.OutputDirectory(source, plain).Should().Be(@"C:\pics");
        PresetNaming.OutputDirectory(source, plain, "converted").Should().Be(@"C:\pics\converted");
        PresetNaming.OutputDirectory(source, plain with { OutputFolder = @"web\small" }, "converted").Should().Be(@"C:\pics\web\small");
        PresetNaming.OutputDirectory(source, plain with { OutputFolder = @"D:\Exports" }).Should().Be(@"D:\Exports");
    }

    [Theory]
    [InlineData("photo (Web JPG)", 1, "photo (Web JPG).jpg")]
    [InlineData("photo (Web JPG)", 2, "photo (Web JPG 2).jpg")]
    [InlineData("photo", 3, "photo (3).jpg")]
    public void Named_candidates_number_taken_names(string baseName, int attempt, string expected)
    {
        Path.GetFileName(OutputPaths.NamedCandidate(@"C:\out", baseName, "JPG", attempt)).Should().Be(expected);
    }

    [Fact]
    public void A_name_equal_to_the_source_is_skipped_so_the_source_is_never_overwritten()
    {
        var source = Path.Combine(_dir, "photo.jpg");
        File.WriteAllText(source, "original");

        var reserved = OutputPaths.ReserveNamed(_dir, "photo", ".jpg", source);

        Path.GetFileName(reserved).Should().Be("photo (2).jpg");
        File.ReadAllText(source).Should().Be("original");
    }

    [Fact]
    public void Reserving_creates_the_folder_and_never_reuses_a_name()
    {
        var source = Path.Combine(_dir, "a.png");
        var output = Path.Combine(_dir, "out");

        var first = OutputPaths.ReserveNamed(output, "a (P)", ".png", source);
        var second = OutputPaths.ReserveNamed(output, "a (P)", ".png", source);

        Path.GetFileName(first).Should().Be("a (P).png");
        Path.GetFileName(second).Should().Be("a (P 2).png");
    }

    [Fact]
    public void Unknown_tokens_are_listed_once()
    {
        PresetNaming.UnknownTokens("{name} {Size} {size} {date}").Should().Equal("{Size}");
    }
}
