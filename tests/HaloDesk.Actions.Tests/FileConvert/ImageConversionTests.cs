using HaloDesk.Actions.FileConvert.Images;
using ImageMagick;
using NSubstitute;

namespace HaloDesk.Actions.Tests.FileConvert;

public sealed class ImageConversionTests : ConversionTestBase
{
    [Theory]
    [InlineData("png", ".png", MagickFormat.Png)]
    [InlineData("jpg", ".jpg", MagickFormat.Jpeg)]
    [InlineData("webp", ".webp", MagickFormat.WebP)]
    [InlineData("avif", ".avif", MagickFormat.Avif)]
    [InlineData("bmp", ".bmp", MagickFormat.Bmp)]
    [InlineData("tiff", ".tiff", MagickFormat.Tiff)]
    public async Task Converts_to_each_raster_format_next_to_the_source(string format, string extension, MagickFormat expected)
    {
        var source = CreateImage("photo.png", 80, 60, transparent: true);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", format)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        var output = PathIn($"photo (converted){extension}");
        result.OutputPath.Should().Be(output);
        using var image = new MagickImage(output);
        image.Format.Should().Be(expected);
        image.Width.Should().Be(80u);
        image.Height.Should().Be(60u);
    }

    [Fact]
    public async Task Jpg_flattens_transparency_onto_white_and_uses_the_quality_setting()
    {
        Config.Settings.Returns(Core.Config.AppSettings.Default with { JpegQuality = 70 });
        var source = CreateImage("logo.png", 40, 40, transparent: true);

        await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", "jpg")), TestContext.Current.CancellationToken);

        using var jpg = new MagickImage(PathIn("logo (converted).jpg"));
        jpg.Quality.Should().BeInRange(65u, 75u);
        var corner = jpg.GetPixels().GetPixel(0, 0).ToColor()!;
        corner.R.Should().BeGreaterThan(240); // white, not black
    }

    [Fact]
    public async Task Ico_contains_multiple_square_sizes_up_to_256()
    {
        var source = CreateImage("app.png", 300, 200);

        await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", "ico")), TestContext.Current.CancellationToken);

        using var icon = new MagickImageCollection(PathIn("app (converted).ico"));
        icon.Select(f => f.Width).Should().BeEquivalentTo(new uint[] { 16, 24, 32, 48, 64, 128, 256 });
        icon.Should().AllSatisfy(f => f.Height.Should().Be(f.Width));
    }

    [Fact]
    public async Task Pdf_output_is_written()
    {
        var source = CreateImage("scan.jpg", 100, 140);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", "pdf")), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        File.ReadAllBytes(PathIn("scan (converted).pdf")).Take(5).Should().Equal("%PDF-"u8.ToArray());
    }

    [Fact]
    public async Task Half_size_keeps_the_format()
    {
        var source = CreateImage("big.jpg", 400, 300);

        await new ImageResizeAction(Toast).ExecuteAsync(Selection(source), Args(("percent", "50")), TestContext.Current.CancellationToken);

        using var image = new MagickImage(PathIn("big (half size).jpg"));
        image.Format.Should().Be(MagickFormat.Jpeg);
        (image.Width, image.Height).Should().Be((200u, 150u));
    }

    [Fact]
    public async Task Grayscale_removes_color()
    {
        var source = CreateImage("color.png", 20, 20);

        await new ImageGrayscaleAction(Toast).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        using var image = new MagickImage(PathIn("color (grayscale).png"));
        var pixel = image.GetPixels().GetPixel(5, 5).ToColor()!;
        pixel.R.Should().Be(pixel.G);
        pixel.G.Should().Be(pixel.B);
    }

    [Fact]
    public async Task Strip_metadata_removes_exif_and_comments()
    {
        var source = PathIn("gps.jpg");
        using (var image = new MagickImage(MagickColors.SkyBlue, 30, 30))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Software, "Secret Camera");
            image.SetProfile(exif);
            image.Comment = "private note";
            image.Write(source, MagickFormat.Jpeg);
        }

        await new ImageStripMetadataAction(Toast).ExecuteAsync(Selection(source), Args(), TestContext.Current.CancellationToken);

        using var stripped = new MagickImage(PathIn("gps (no metadata).jpg"));
        stripped.GetExifProfile().Should().BeNull();
        stripped.Comment.Should().BeNullOrEmpty();
        using var original = new MagickImage(source);
        original.GetExifProfile().Should().NotBeNull("the source must stay untouched");
    }

    [Fact]
    public async Task Twenty_mixed_images_convert_with_progress_and_originals_untouched()
    {
        // Phase 4 acceptance: 20 mixed images, progress toast, originals untouched.
        var sources = Enumerable.Range(0, 20).Select(i => (i % 4) switch
        {
            0 => CreateImage($"img{i}.png", 64, 48, transparent: true),
            1 => CreateImage($"img{i}.jpg", 50, 50),
            2 => CreateImage($"img{i}.bmp", 30, 70),
            _ => CreateImage($"img{i}.webp", 90, 20),
        }).ToArray();
        var before = sources.ToDictionary(s => s, Sha);

        var result = await WithDirectProgress(() => new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(sources), Args(("format", "png")), TestContext.Current.CancellationToken));

        result.Success.Should().BeTrue(result.Message);
        result.Message.Should().Contain("20 files");
        Toast.Received(1).StartProgress(Arg.Any<string>(), 20);
        Progress.Received().Report(20, 0);
        Progress.Received(1).Dispose();
        sources.Should().AllSatisfy(s => Sha(s).Should().Be(before[s]));
        Directory.GetFiles(Dir, "* (converted).png").Should().HaveCount(20);
    }

    [Fact]
    public async Task Converting_twice_numbers_the_second_output()
    {
        var source = CreateImage("same.webp", 10, 10);
        var action = new ImageConvertAction(Toast, Config);

        await action.ExecuteAsync(Selection(source), Args(("format", "png")), TestContext.Current.CancellationToken);
        var second = await action.ExecuteAsync(Selection(source), Args(("format", "png")), TestContext.Current.CancellationToken);

        second.OutputPath.Should().Be(PathIn("same (converted 2).png"));
    }

    [Fact]
    public async Task Corrupt_files_fail_individually_and_leave_no_empty_outputs()
    {
        var good = CreateImage("good.png", 10, 10);
        var bad = PathIn("bad.png");
        File.WriteAllText(bad, "not an image");

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(good, bad), Args(("format", "jpg")), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("1 failed").And.Contain("bad.png");
        File.Exists(PathIn("good (converted).jpg")).Should().BeTrue();
        File.Exists(PathIn("bad (converted).jpg")).Should().BeFalse();
    }

    [Fact]
    public async Task Cancel_from_the_progress_toast_stops_the_batch()
    {
        // Not disposed: Progress<T> reports on the thread pool, so a late Report can call Cancel after the test ends.
        var cts = new CancellationTokenSource();
        Progress.Cancellation.Returns(cts.Token);
        var sources = Enumerable.Range(0, 12).Select(i => CreateImage($"c{i}.png", 200, 200)).ToArray();
        Progress.When(p => p.Report(Arg.Any<int>(), Arg.Any<int>())).Do(_ => cts.Cancel());

        var result = await WithDirectProgress(() => new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(sources), Args(("format", "jpg")), TestContext.Current.CancellationToken));

        result.Message.Should().Contain("cancelled");
        Directory.GetFiles(Dir, "*(converted).jpg").Length.Should().BeLessThan(12);
        Directory.GetFiles(Dir, "*.jpg").Should().AllSatisfy(f => new FileInfo(f).Length.Should().BeGreaterThan(0));
    }

    [Theory]
    [InlineData("raw")]
    [InlineData("")]
    public async Task Unknown_format_is_rejected_before_any_work(string format)
    {
        var source = CreateImage("x.png", 10, 10);

        var result = await new ImageConvertAction(Toast, Config).ExecuteAsync(Selection(source), Args(("format", format)), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        Toast.DidNotReceiveWithAnyArgs().StartProgress(default!, default);
    }

    [Fact]
    public void Image_actions_need_an_all_image_selection()
    {
        var action = new ImageConvertAction(Toast, Config);

        action.CanExecute(Selection(@"C:\a.png", @"C:\b.JPG")).Should().BeTrue();
        action.CanExecute(Selection(@"C:\a.png", @"C:\b.txt")).Should().BeFalse();
        action.CanExecute(Selection()).Should().BeFalse();
    }
}
