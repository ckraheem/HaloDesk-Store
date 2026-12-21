using System.Diagnostics;
using HaloDesk.Actions.FileConvert.Media;
using HaloDesk.Core.Config;
using NSubstitute;

namespace HaloDesk.Actions.Tests.FileConvert;

public sealed class MediaConversionTests : ConversionTestBase
{
    [Fact]
    public void Media_actions_are_unavailable_without_ffmpeg()
    {
        // Phase 4 acceptance: media actions are hidden (CanExecute = false) when ffmpeg is not configured.
        var action = new MediaConvertAction(Toast, Config);

        action.CanExecute(Selection(@"C:\clip.mp4")).Should().BeFalse();

        Config.Settings.Returns(AppSettings.Default with { FfmpegPath = @"C:\nowhere\ffmpeg.exe" });
        action.CanExecute(Selection(@"C:\clip.mp4")).Should().BeFalse();
    }

    [Fact]
    public async Task Running_without_ffmpeg_explains_the_setting()
    {
        var result = await new MediaConvertAction(Toast, Config).ExecuteAsync(Selection(PathIn("clip.mp4")), Args(("preset", "mp3")), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("ffmpegPath");
    }

    [Fact]
    public void Ffmpeg_path_may_be_the_exe_or_its_folder()
    {
        var folder = Directory.CreateDirectory(PathIn("bin")).FullName;
        File.WriteAllText(Path.Combine(folder, "ffmpeg.exe"), string.Empty);

        MediaConvertAction.FfmpegFolder(folder).Should().Be(folder);
        MediaConvertAction.FfmpegFolder(Path.Combine(folder, "ffmpeg.exe")).Should().Be(folder);
        MediaConvertAction.FfmpegFolder($"\"{Path.Combine(folder, "ffmpeg.exe")}\"").Should().Be(folder);
        MediaConvertAction.FfmpegFolder(string.Empty).Should().BeNull();
    }

    [Theory]
    [InlineData("mp3", "clip (audio).mp3")]
    [InlineData("720p", "clip (720p).mp4")]
    [InlineData("gif", "clip (converted).gif")]
    public async Task Converts_with_a_real_ffmpeg(string preset, string expectedName)
    {
        var ffmpeg = FindFfmpeg();
        Assert.SkipWhen(ffmpeg is null, "ffmpeg.exe not found (set HALODESK_TEST_FFMPEG or put ffmpeg on PATH)");
        Config.Settings.Returns(AppSettings.Default with { FfmpegPath = ffmpeg! });
        var source = PathIn("clip.mp4");
        MakeTestClip(ffmpeg!, source);
        var action = new MediaConvertAction(Toast, Config);
        action.CanExecute(Selection(source)).Should().BeTrue();

        var result = await action.ExecuteAsync(Selection(source), Args(("preset", preset)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        new FileInfo(PathIn(expectedName)).Length.Should().BeGreaterThan(0);
    }

    private static string? FindFfmpeg()
    {
        var configured = Environment.GetEnvironmentVariable("HALODESK_TEST_FFMPEG");
        if (MediaConvertAction.FfmpegFolder(configured) is { } folder)
        {
            return Path.Combine(folder, "ffmpeg.exe");
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir.Trim(), "ffmpeg.exe"))
            .FirstOrDefault(File.Exists);
    }

    private static void MakeTestClip(string ffmpeg, string output)
    {
        // Two seconds of a test pattern with a tone, 1280x720.
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var arg in new[] { "-y", "-f", "lavfi", "-i", "testsrc=size=1280x720:rate=24:duration=2", "-f", "lavfi", "-i", "sine=frequency=440:duration=2", "-shortest", "-c:v", "libx264", "-c:a", "aac", output })
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        process.StandardError.ReadToEnd();
        process.WaitForExit(30_000).Should().BeTrue();
        process.ExitCode.Should().Be(0);
    }
}
