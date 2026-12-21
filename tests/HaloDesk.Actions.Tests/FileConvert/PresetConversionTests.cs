using HaloDesk.Actions.FileConvert.Images;
using HaloDesk.Actions.FileConvert.Watch;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Presets;
using ImageMagick;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Actions.Tests.FileConvert;

public sealed class PresetConversionTests : ConversionTestBase
{
    private static readonly ConversionPreset Web = new() { Name = "Web JPG", Format = "jpg", Quality = 60, MaxWidth = 100, MaxHeight = 100, StripMetadata = true };

    public PresetConversionTests() => UsePresets(new PresetsDocument { Presets = [Web] });

    [Fact]
    public async Task A_preset_shrinks_to_fit_and_names_the_output_after_itself()
    {
        var source = CreateImage("wide.png", 400, 200);
        var before = Sha(source);

        var result = await Convert(source, "web jpg");

        result.Success.Should().BeTrue(result.Message);
        result.OutputPath.Should().Be(PathIn("wide (Web JPG).jpg"));
        using var image = new MagickImage(result.OutputPath!);
        image.Format.Should().Be(MagickFormat.Jpeg);
        (image.Width, image.Height).Should().Be((100u, 50u));
        image.Quality.Should().BeInRange(55u, 65u);
        Sha(source).Should().Be(before);
    }

    [Fact]
    public async Task Small_images_are_never_enlarged()
    {
        var source = CreateImage("icon.png", 40, 30);

        var result = await Convert(source, "Web JPG");

        using var image = new MagickImage(result.OutputPath!);
        (image.Width, image.Height).Should().Be((40u, 30u));
    }

    [Fact]
    public async Task Converting_twice_numbers_the_second_output()
    {
        var source = CreateImage("a.png", 50, 50);

        await Convert(source, "Web JPG");
        var second = await Convert(source, "Web JPG");

        second.OutputPath.Should().Be(PathIn("a (Web JPG 2).jpg"));
    }

    [Fact]
    public async Task A_preset_named_like_the_source_never_overwrites_it()
    {
        UsePresets(new PresetsDocument { Presets = [new() { Name = "Same", Format = "png", FileName = "{name}" }] });
        var source = CreateImage("same.png", 20, 20);
        var before = Sha(source);

        var result = await Convert(source, "Same");

        result.OutputPath.Should().Be(PathIn("same (2).png"));
        Sha(source).Should().Be(before);
    }

    [Fact]
    public async Task Folder_file_name_grayscale_dpi_and_background_are_applied()
    {
        UsePresets(new PresetsDocument
        {
            Presets = [new() { Name = "Print", Format = "png", Grayscale = true, Dpi = 300, Background = "#00FF00", OutputFolder = @"out\print", FileName = "{preset} - {name}" }],
        });
        var source = CreateImage("logo.png", 40, 40, transparent: true);

        var result = await Convert(source, "Print");

        result.OutputPath.Should().Be(PathIn(@"out\print\Print - logo.png"));
        using var image = new MagickImage(result.OutputPath!);
        image.Density.ChangeUnits(DensityUnit.PixelsPerInch).X.Should().BeApproximately(300, 1);
        image.HasAlpha.Should().BeFalse();
        var corner = image.GetPixels().GetPixel(0, 0).ToColor()!;
        corner.R.Should().Be(corner.G).And.Be(corner.B); // gray, from the green background
        corner.G.Should().BeGreaterThan(100);
    }

    [Fact]
    public async Task Strip_metadata_removes_comments()
    {
        var source = PathIn("camera.jpg");
        using (var original = new MagickImage(MagickColors.Gray, 60, 40))
        {
            original.Comment = "private note";
            original.Write(source, MagickFormat.Jpeg);
        }

        var result = await Convert(source, "Web JPG");

        using var image = new MagickImage(result.OutputPath!);
        image.Comment.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task Unknown_preset_is_reported_and_nothing_is_written()
    {
        var source = CreateImage("x.png", 10, 10);

        var result = await Convert(source, "Missing");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("no preset named \"Missing\"");
        Directory.GetFiles(Dir).Should().ContainSingle();
    }

    [Theory]
    [InlineData("jxl", MagickFormat.Jxl)]
    [InlineData("gif", MagickFormat.Gif)]
    public async Task New_output_formats_are_written(string format, MagickFormat expected)
    {
        var source = CreateImage("pic.png", 64, 48);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", format)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var image = new MagickImage(result.OutputPath!);
        image.Format.Should().Be(expected);
        (image.Width, image.Height).Should().Be((64u, 48u));
    }

    [Theory]
    [InlineData("pic.tga")]
    [InlineData("pic.psd")]
    [InlineData("pic.jxl")]
    public async Task New_input_formats_are_read(string name)
    {
        var source = CreateImage(name, 32, 24);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", "png")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var image = new MagickImage(result.OutputPath!);
        (image.Width, image.Height).Should().Be((32u, 24u));
    }

    [Fact]
    public async Task Svg_is_rasterized()
    {
        var source = PathIn("shape.svg");
        await File.WriteAllTextAsync(source, """<svg xmlns="http://www.w3.org/2000/svg" width="120" height="80"><rect width="120" height="80" fill="#3366ff"/></svg>""", TestContext.Current.CancellationToken);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", "png")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        using var image = new MagickImage(result.OutputPath!);
        (image.Width, image.Height).Should().Be((120u, 80u));
    }

    [Fact]
    public void Every_preset_format_has_a_writer()
    {
        PresetFormats.All.Should().AllSatisfy(f => ImageCodec.Targets.Should().ContainKey(f));
    }

    [Fact]
    public void The_provider_lists_presets_as_convert_slices()
    {
        UsePresets(new PresetsDocument { Presets = [Web, new() { Name = "PNG", Format = "png" }] });

        var items = new PresetRingProvider(Config).GetItems(ActionContext.Empty, 1);

        var item = items.Should().ContainSingle().Subject;
        item.Title.Should().Be("Web JPG");
        item.ActionId.Should().Be("image.convert");
        item.Args!["preset"].Should().Be("Web JPG");
        item.Subtitle.Should().Be("JPG 60% ≤100");
    }

    [Fact]
    public async Task A_watch_folder_converts_a_dropped_file_and_moves_the_original()
    {
        var inbox = Directory.CreateDirectory(PathIn("inbox")).FullName;
        UsePresets(new PresetsDocument
        {
            Presets = [Web],
            WatchFolders = [new() { Folder = inbox, Preset = "Web JPG", MoveOriginalsTo = "originals" }],
        });
        using var service = NewWatcher();
        var converted = new TaskCompletionSource<string>();
        service.Converted += (_, output) => converted.TrySetResult(output);
        service.Start();
        service.ActiveFolders.Should().ContainSingle();

        var staged = CreateImage("dropped.png", 300, 150);
        File.Move(staged, Path.Combine(inbox, "dropped.png"));

        var output = await converted.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        output.Should().Be(Path.Combine(inbox, "converted", "dropped (Web JPG).jpg"));
        await WaitUntil(() => File.Exists(Path.Combine(inbox, "originals", "dropped.png")));
        File.Exists(Path.Combine(inbox, "dropped.png")).Should().BeFalse();
    }

    [Fact]
    public async Task Files_waiting_in_a_folder_are_converted_after_a_restart_when_originals_move()
    {
        var inbox = Directory.CreateDirectory(PathIn("inbox")).FullName;
        var waiting = CreateImage(@"inbox\old.png", 50, 50);
        UsePresets(new PresetsDocument
        {
            Presets = [Web],
            WatchFolders = [new() { Folder = inbox, Preset = "Web JPG", MoveOriginalsTo = "done" }],
        });
        using var service = NewWatcher();
        var converted = new TaskCompletionSource<string>();
        service.Converted += (_, output) => converted.TrySetResult(output);

        service.Start();

        await converted.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await WaitUntil(() => !File.Exists(waiting));
        File.Exists(Path.Combine(inbox, "done", "old.png")).Should().BeTrue();
    }

    [Fact]
    public void Paused_and_missing_folders_are_not_watched()
    {
        var inbox = Directory.CreateDirectory(PathIn("inbox")).FullName;
        UsePresets(new PresetsDocument
        {
            Presets = [Web],
            WatchFolders =
            [
                new() { Folder = inbox, Preset = "Web JPG", Paused = true },
                new() { Folder = PathIn("missing"), Preset = "Web JPG" },
            ],
        });
        using var service = NewWatcher();

        service.Start();

        service.ActiveFolders.Should().BeEmpty();
        Toast.Received(1).Show(Arg.Is<string>(m => m.Contains("not found", StringComparison.Ordinal)), Core.Notifications.ToastKind.Error);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        condition().Should().BeTrue();
    }

    private WatchFolderService NewWatcher() =>
        new(Config, new PresetConverter(Config, TimeProvider.System), Toast, NullLogger<WatchFolderService>.Instance, TimeSpan.FromMilliseconds(200));

    private void UsePresets(PresetsDocument document) => Config.Presets.Returns(document);

    private Task<ActionResult> Convert(string source, string preset) =>
        new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("preset", preset)), TestContext.Current.CancellationToken);
}
