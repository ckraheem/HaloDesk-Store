using HaloDesk.Actions.Builtin;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace HaloDesk.Actions.Tests.Builtin;

public sealed class LaunchActionTests : IDisposable
{
    private readonly IProcessLauncher _launcher = Substitute.For<IProcessLauncher>();
    private readonly string _tempDir = Directory.CreateTempSubdirectory("halodesk-tests-").FullName;

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    [Fact]
    public async Task LaunchApp_passes_arguments_as_a_list()
    {
        var action = new LaunchAppAction(_launcher);
        var args = Args(("path", "notepad"), ("arg1", "C:\\a b\\file.txt"), ("arg2", "& calc"));

        var result = await action.ExecuteAsync(ActionContext.Empty, args, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r =>
            r.FileName == "notepad" && r.Arguments.Count == 2 && r.Arguments[0] == "C:\\a b\\file.txt" && r.Arguments[1] == "& calc"));
    }

    [Fact]
    public async Task LaunchApp_without_path_fails_without_launching()
    {
        var result = await new LaunchAppAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _launcher.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Fact]
    public async Task LaunchApp_reports_launcher_exceptions_as_failure()
    {
        _launcher.When(l => l.Start(Arg.Any<ProcessLaunchRequest>())).Throw(new InvalidOperationException("boom"));

        var result = await new LaunchAppAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(("path", "x.exe")), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("boom");
    }

    [Fact]
    public async Task LaunchPath_opens_existing_folder()
    {
        var result = await new LaunchPathAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(("path", _tempDir)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r => r.FileName == _tempDir && r.UseShellExecute));
    }

    [Fact]
    public async Task LaunchPath_fails_for_missing_path()
    {
        var missing = Path.Combine(_tempDir, "nope.txt");

        var result = await new LaunchPathAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(("path", missing)), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _launcher.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Theory]
    [InlineData("https://learn.microsoft.com/dotnet")]
    [InlineData("http://localhost:5000/")]
    public async Task LaunchUrl_opens_web_urls(string url)
    {
        var result = await new LaunchUrlAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(("url", url)), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r => r.FileName.StartsWith("http", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-settings:privacy")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    [InlineData("")]
    public async Task LaunchUrl_rejects_non_web_urls(string url)
    {
        var result = await new LaunchUrlAction(_launcher).ExecuteAsync(ActionContext.Empty, Args(("url", url)), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _launcher.DidNotReceiveWithAnyArgs().Start(default!);
    }

    private static Dictionary<string, string> Args(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);
}
