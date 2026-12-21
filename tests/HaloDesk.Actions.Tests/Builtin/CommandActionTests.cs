#pragma warning disable xUnit1051 // Received() checks match any token with Arg.Any<CancellationToken>().
using HaloDesk.Actions.Builtin;
using HaloDesk.Actions.Builtin.Commands;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Projects;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace HaloDesk.Actions.Tests.Builtin;

public sealed class CommandActionTests : IDisposable
{
    private static readonly string[] NotepadArgs = [@"C:\a b\c.txt", "& del *"];
    private static readonly string[] ListArgs = ["list"];

    private readonly IProcessLauncher _launcher = Substitute.For<IProcessLauncher>();
    private readonly IToastService _toast = Substitute.For<IToastService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IConfigStore _config = Substitute.For<IConfigStore>();
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-cmd-").FullName;

    public CommandActionTests()
    {
        _config.Settings.Returns(AppSettings.Default);
        _clipboard.SetTextAsync(default!, default).ReturnsForAnyArgs(true);
        _launcher.RunAsync(default!, default).ReturnsForAnyArgs(new ProcessRunResult(0, false, ["Already up to date."]));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // ---- Confirmation (acceptance: every side-effecting command asks first) ----

    [Fact]
    public void Commands_ask_before_running_unless_the_slice_opts_out()
    {
        var action = new CmdRunAction(_launcher, _toast, _config);

        action.RequiresConfirmation.Should().BeTrue();
        ConfirmationPolicy.For(action, ActionContext.Empty, Args(("path", "git"))).Should().NotBeNull();
        ConfirmationPolicy.For(action, ActionContext.Empty, Args(("path", "git"), ("confirm", "false"))).Should().BeNull();
    }

    [Fact]
    public void The_prompt_shows_the_exact_command_and_folder()
    {
        var prompt = new CmdRunAction(_launcher, _toast, _config).Describe(ActionContext.Empty, Args(("path", "git"), ("arg1", "pull"), ("arg2", "--ff-only"), ("workingDirectory", @"C:\repo")));

        prompt.Title.Should().Be("Run \"git pull\"?");
        prompt.Detail.Should().Be("git pull --ff-only\nin C:\\repo");
        prompt.Elevated.Should().BeFalse();
    }

    // ---- cmd.run ----

    [Fact]
    public async Task Window_mode_starts_the_program_with_an_argument_list_and_no_shell()
    {
        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "%SystemRoot%\\notepad.exe"), ("arg1", "C:\\a b\\c.txt"), ("arg2", "& del *"));

        result.Success.Should().BeTrue();
        var notepad = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "notepad.exe");
        _launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r =>
            r.FileName == notepad && !r.UseShellExecute && !r.RunAsAdministrator
            && r.Arguments.SequenceEqual(NotepadArgs)));
    }

    [Fact]
    public async Task Background_mode_waits_and_reports_the_last_output_line()
    {
        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "git"), ("arg1", "pull"), ("workingDirectory", _dir), ("mode", "background"), ("timeout", "30"));

        result.Should().Be(new ActionResult(true, "git pull finished: Already up to date."));
        await _launcher.Received(1).RunAsync(
            Arg.Is<ProcessRunRequest>(r => r.FileName == "git" && r.WorkingDirectory == _dir && r.CaptureOutput && r.Timeout == TimeSpan.FromSeconds(30)),
            Arg.Any<CancellationToken>());
        _toast.Received(1).StartProgress("Running git pull", 1);
    }

    [Theory]
    [InlineData("mode", "hidden", "Unknown mode")]
    [InlineData("timeout", "0", "timeout")]
    [InlineData("timeout", "soon", "timeout")]
    public async Task Invalid_options_fail_without_running(string key, string value, string message)
    {
        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "git"), (key, value));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain(message);
        _launcher.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Project_placeholder_uses_the_project_folder_setting()
    {
        _config.Settings.Returns(AppSettings.Default with { ProjectFolder = _dir });

        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "dotnet"), ("arg1", "build"), ("arg2", @"{project}\App.sln"), ("workingDirectory", "{project}"));

        result.Success.Should().BeTrue(result.Message);
        _launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r => r.WorkingDirectory == _dir && r.Arguments[1] == Path.Combine(_dir, "App.sln")));
    }

    [Fact]
    public async Task Project_placeholder_uses_the_project_of_the_window()
    {
        _config.Settings.Returns(AppSettings.Default with { ProjectFolder = @"C:\other" });
        var projects = Substitute.For<IProjectFolderResolver>();
        projects.ResolveAsync(default!, default).ReturnsForAnyArgs(new ProjectFolder(_dir, ProjectFolderSource.VisualStudio));
        var action = new CmdRunAction(_launcher, _toast, _config, projects);

        action.CanExecute(ActionContext.Empty).Should().BeTrue();
        var result = await Run(action, ("path", "dotnet"), ("arg1", "build"), ("workingDirectory", "{project}"), ("mode", "background"));

        projects.Received(1).Prefetch(ActionContext.Empty);
        result.Success.Should().BeTrue(result.Message);
        await _launcher.Received(1).RunAsync(Arg.Is<ProcessRunRequest>(r => r.WorkingDirectory == _dir), Arg.Any<CancellationToken>());
        _toast.Received(1).StartProgress($"Running dotnet build in {Path.GetFileName(_dir)}", 1);
    }

    [Fact]
    public void The_prompt_shows_the_folder_found_for_the_window()
    {
        var projects = Substitute.For<IProjectFolderResolver>();
        projects.TryPeek(default!, out _).ReturnsForAnyArgs(x =>
        {
            x[1] = new ProjectFolder(@"F:\source\HaloDesk", ProjectFolderSource.VisualStudio);
            return true;
        });

        var prompt = new CmdRunAction(_launcher, _toast, _config, projects).Describe(ActionContext.Empty, Args(("path", "git"), ("arg1", "pull"), ("workingDirectory", "{project}")));

        prompt.Detail.Should().Be("git pull\nin F:\\source\\HaloDesk");
    }

    [Fact]
    public async Task Project_placeholder_without_a_project_folder_says_where_to_set_it()
    {
        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "dotnet"), ("workingDirectory", "{project}"));

        result.Message.Should().Contain("Settings");
        _launcher.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Missing_working_directory_fails_without_running()
    {
        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "git"), ("workingDirectory", Path.Combine(_dir, "missing")));

        result.Message.Should().Contain("does not exist");
        _launcher.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Launcher_errors_become_failed_results()
    {
        _launcher.When(l => l.Start(Arg.Any<ProcessLaunchRequest>())).Throw(new System.ComponentModel.Win32Exception(2, "The system cannot find the file specified."));

        var result = await Run(new CmdRunAction(_launcher, _toast, _config), ("path", "nosuchtool"));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("cannot find the file");
    }

    [Theory]
    [InlineData(0, false, new[] { "line 1", "  done  " }, true, "git pull finished: done")]
    [InlineData(0, false, new string[0], true, "git pull finished")]
    [InlineData(1, false, new[] { "fatal: not a git repository" }, false, "git pull failed (exit code 1): fatal: not a git repository")]
    [InlineData(null, true, new string[0], false, "git pull was stopped after 120 s (timeout).")]
    public void Run_results_are_described_for_the_toast(int? exitCode, bool timedOut, string[] lines, bool success, string message) =>
        CommandRunner.Describe("git pull", new ProcessRunResult(exitCode, timedOut, lines), TimeSpan.FromMinutes(2))
            .Should().Be(new ActionResult(success, message));

    [Fact]
    public async Task Sql_copy_reads_a_saved_query_file()
    {
        var path = Path.Combine(_dir, "orders.sql");
        File.WriteAllText(path, "SELECT 1;", System.Text.Encoding.Unicode); // SSMS often saves UTF-16

        var result = await Run(new SqlCopyAction(_clipboard), ("path", path));

        result.Should().Be(new ActionResult(true, "Query copied"));
        await _clipboard.Received(1).SetTextAsync("SELECT 1;", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sql_copy_inline_text_and_errors()
    {
        (await Run(new SqlCopyAction(_clipboard), ("text", "SELECT 2;"))).Success.Should().BeTrue();
        await _clipboard.Received(1).SetTextAsync("SELECT 2;", Arg.Any<CancellationToken>());

        (await Run(new SqlCopyAction(_clipboard), ("path", Path.Combine(_dir, "none.sql")))).Message.Should().Contain("does not exist");
        (await Run(new SqlCopyAction(_clipboard))).Message.Should().Contain("\"path\"");

        _clipboard.SetTextAsync(default!, default).ReturnsForAnyArgs(false);
        (await Run(new SqlCopyAction(_clipboard), ("text", "x"))).Message.Should().Contain("busy");
    }

    private static Dictionary<string, string> Args(params (string Key, string Value)[] args) => args.ToDictionary(a => a.Key, a => a.Value);

    private static Task<ActionResult> Run(IRadialAction action, params (string Key, string Value)[] args) =>
        action.ExecuteAsync(ActionContext.Empty, Args(args), TestContext.Current.CancellationToken);
}
