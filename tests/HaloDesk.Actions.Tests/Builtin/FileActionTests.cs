using HaloDesk.Actions.Builtin;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Builtin;

public class FileActionTests
{
    private static readonly ActionContext NoSelection = ActionContext.Empty;
    private static readonly ActionContext TwoFiles = ActionContext.Empty with { SelectedFiles = [@"C:\a b\one.png", @"C:\two.jpg"] };
    private static readonly Dictionary<string, string> NoArgs = [];

    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IProcessLauncher _launcher = Substitute.For<IProcessLauncher>();
    private readonly IShellService _shell = Substitute.For<IShellService>();

    [Fact]
    public void File_actions_are_only_available_with_a_selection()
    {
        IRadialAction[] actions = [new FilesOpenAction(_launcher), new FilesCopyPathsAction(_clipboard), new FilesShowInFolderAction(_shell)];

        actions.Should().AllSatisfy(a =>
        {
            a.CanExecute(NoSelection).Should().BeFalse();
            a.CanExecute(TwoFiles).Should().BeTrue();
        });
    }

    [Fact]
    public async Task CopyPaths_puts_one_path_per_line()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await new FilesCopyPathsAction(_clipboard).ExecuteAsync(TwoFiles, NoArgs, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Copied 2 paths");
        await _clipboard.Received(1).SetTextAsync("C:\\a b\\one.png\r\nC:\\two.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CopyPaths_can_quote_paths()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        await new FilesCopyPathsAction(_clipboard).ExecuteAsync(TwoFiles, new Dictionary<string, string> { ["quote"] = "true" }, TestContext.Current.CancellationToken);

        await _clipboard.Received(1).SetTextAsync("\"C:\\a b\\one.png\"\r\n\"C:\\two.jpg\"", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Open_starts_each_file_through_the_shell()
    {
        var result = await new FilesOpenAction(_launcher).ExecuteAsync(TwoFiles, NoArgs, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _launcher.Received(2).Start(Arg.Is<ProcessLaunchRequest>(r => r.UseShellExecute && r.Arguments.Count == 0));
    }

    [Fact]
    public async Task Open_refuses_large_selections()
    {
        var many = ActionContext.Empty with { SelectedFiles = Enumerable.Range(0, FilesOpenAction.MaxFiles + 1).Select(i => $@"C:\f{i}.png").ToList() };

        var result = await new FilesOpenAction(_launcher).ExecuteAsync(many, NoArgs, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _launcher.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Fact]
    public async Task ShowInFolder_passes_the_selection_and_reports_failure()
    {
        _shell.ShowInFolder(Arg.Any<IReadOnlyList<string>>()).Returns(false);

        var result = await new FilesShowInFolderAction(_shell).ExecuteAsync(TwoFiles, NoArgs, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _shell.Received(1).ShowInFolder(TwoFiles.SelectedFiles);
    }

    [Fact]
    public async Task Actions_fail_gracefully_without_a_selection()
    {
        var copy = await new FilesCopyPathsAction(_clipboard).ExecuteAsync(NoSelection, NoArgs, TestContext.Current.CancellationToken);
        var open = await new FilesOpenAction(_launcher).ExecuteAsync(NoSelection, NoArgs, TestContext.Current.CancellationToken);

        copy.Success.Should().BeFalse();
        open.Success.Should().BeFalse();
    }
}
