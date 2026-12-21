using HaloDesk.Core.Config;
using HaloDesk.Core.Presets;

namespace HaloDesk.Core.Tests.Config;

public class PresetsParserTests
{
    private static readonly ConversionPreset Web = new() { Name = "Web JPG", Format = "jpg", Quality = 82, MaxWidth = 1920, MaxHeight = 1920, StripMetadata = true };

    [Fact]
    public void Built_in_default_presets_are_valid()
    {
        var result = PresetsParser.Parse(DefaultConfig.PresetsJson);

        result.Errors.Should().BeEmpty();
        result.Value!.Presets.Select(p => p.Name).Should().Contain(["Web JPG", "JPEG XL", "Thumbnail"]);
        result.Value.WatchFolders.Should().BeEmpty();
    }

    [Fact]
    public void Presets_and_watch_folders_round_trip_through_json()
    {
        var document = new PresetsDocument
        {
            Presets =
            [
                Web,
                new() { Name = "Print", Format = "tiff", Dpi = 300, Grayscale = true, Background = "#FFEEDD", OutputFolder = "print", FileName = "{date} {name}" },
            ],
            WatchFolders = [new() { Folder = @"C:\Inbox", Preset = "web jpg", MoveOriginalsTo = "originals", Paused = true }],
        };

        var json = PresetsParser.Serialize(document);
        var parsed = PresetsParser.Parse(json);

        parsed.Errors.Should().BeEmpty();
        parsed.Value.Should().BeEquivalentTo(document);
        json.Should().Contain("\"name\": \"Web JPG\"").And.NotContain("\"grayscale\": false").And.NotContain("\\u");
    }

    [Fact]
    public void Find_ignores_case_and_spaces()
    {
        var document = new PresetsDocument { Presets = [Web] };

        document.Find(" web jpg ").Should().Be(Web);
        document.Find("nope").Should().BeNull();
        document.Find(null).Should().BeNull();
    }

    [Theory]
    [InlineData("""{ "name": "", "format": "png" }""", "needs a \"name\"")]
    [InlineData("""{ "name": "a/b", "format": "png" }""", "without")]
    [InlineData("""{ "name": "X", "format": "raw" }""", "\"format\" must be one of")]
    [InlineData("""{ "name": "X", "format": "jpg", "quality": 0 }""", "quality")]
    [InlineData("""{ "name": "X", "format": "jpg", "maxWidth": -5 }""", "maxWidth")]
    [InlineData("""{ "name": "X", "format": "jpg", "dpi": 5000 }""", "dpi")]
    [InlineData("""{ "name": "X", "format": "jpg", "background": "white" }""", "background")]
    [InlineData("""{ "name": "X", "format": "jpg", "outputFolder": "..\\up" }""", "outputFolder")]
    [InlineData("""{ "name": "X", "format": "jpg", "fileName": "{name} {size}" }""", "{size}")]
    [InlineData("""{ "name": "X", "format": "jpg", "fileName": "a:b" }""", "fileName")]
    public void Invalid_presets_are_reported(string preset, string expected)
    {
        var result = PresetsParser.Parse($$"""{ "presets": [ {{preset}} ] }""");

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Message.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Duplicate_names_are_refused()
    {
        var result = PresetsParser.Parse("""{ "presets": [ { "name": "A", "format": "png" }, { "name": "a", "format": "jpg" } ] }""");

        result.Errors.Should().ContainSingle().Which.Message.Should().Contain("twice");
    }

    [Fact]
    public void Aliases_and_output_folder_forms_are_accepted()
    {
        var result = PresetsParser.Parse("""
            { "presets": [
                { "name": "A", "format": "JPEG", "outputFolder": "out\\small" },
                { "name": "B", "format": "tif", "outputFolder": "C:\\Exports" },
                { "name": "C", "format": ".png", "outputFolder": "%TEMP%\\x" },
            ] }
            """);

        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Watch_folders_are_checked()
    {
        var result = PresetsParser.Parse("""
            {
              "presets": [ { "name": "Loop", "format": "png", "outputFolder": "C:\\Inbox" } ],
              "watchFolders": [
                { "folder": "relative", "preset": "Loop" },
                { "folder": "C:\\Inbox", "preset": "Missing" },
                { "folder": "C:\\Inbox\\", "preset": "Loop", "moveOriginalsTo": "a\\b" },
              ]
            }
            """);

        var messages = result.Errors.Select(e => e.Message).ToList();
        messages.Should().Contain(m => m.Contains("must be a full path", StringComparison.Ordinal));
        messages.Should().Contain(m => m.Contains("no preset named \"Missing\"", StringComparison.Ordinal));
        messages.Should().Contain(m => m.Contains("appears twice", StringComparison.Ordinal));
        messages.Should().Contain(m => m.Contains("writes into the watched folder", StringComparison.Ordinal));
        messages.Should().Contain(m => m.Contains("moveOriginalsTo", StringComparison.Ordinal));
    }

    [Fact]
    public void Unknown_properties_are_reported_with_a_line()
    {
        var result = PresetsParser.Parse("{\n  \"presets\": [\n    { \"name\": \"A\", \"format\": \"png\", \"qualty\": 5 }\n  ]\n}");

        result.Errors.Should().ContainSingle().Which.Line.Should().Be(3);
    }

    [Fact]
    public void Summary_is_short_enough_for_a_slice()
    {
        Web.Summary.Should().Be("JPG 82% ≤1920");
        new ConversionPreset { Format = "png", MaxWidth = 800 }.Summary.Should().Be("PNG ≤800");
        new ConversionPreset { Format = "tiff", Dpi = 300, Grayscale = true, Quality = 50 }.Summary.Should().Be("TIFF 300 dpi gray");
    }
}
