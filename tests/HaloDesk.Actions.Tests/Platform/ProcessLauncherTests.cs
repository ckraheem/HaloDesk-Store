using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Processes;

namespace HaloDesk.Actions.Tests.Platform;

/// <summary>Runs real Windows tools to check output capture, exit codes, timeouts and argument passing.</summary>
public class ProcessLauncherTests
{
    private static readonly string System32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
    private readonly ProcessLauncher _launcher = new();

    [Fact]
    public async Task Captures_output_and_the_exit_code()
    {
        var result = await _launcher.RunAsync(
            new ProcessRunRequest(Path.Combine(System32, "whoami.exe"), [], null, TimeSpan.FromSeconds(30)),
            TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0);
        result.TimedOut.Should().BeFalse();
        result.LastLines.Should().ContainSingle().Which.Should().Contain(Environment.UserName.ToLowerInvariant());
    }

    [Fact]
    public async Task Arguments_with_spaces_and_shell_characters_arrive_as_one_argument_each()
    {
        var result = await _launcher.RunAsync(
            new ProcessRunRequest(Path.Combine(System32, "where.exe"), ["/q", "no such & thing | here"], null, TimeSpan.FromSeconds(30)),
            TestContext.Current.CancellationToken);

        // "where /q" exits 1 when nothing matches; it would exit 2 (bad syntax) if the argument had been split or run by a shell.
        result.ExitCode.Should().Be(1);
    }

    [Fact]
    public async Task Timeout_kills_the_process()
    {
        var started = DateTime.UtcNow;

        var result = await _launcher.RunAsync(
            new ProcessRunRequest(Path.Combine(System32, "ping.exe"), ["-n", "30", "127.0.0.1"], null, TimeSpan.FromSeconds(1)),
            TestContext.Current.CancellationToken);

        result.TimedOut.Should().BeTrue();
        result.ExitCode.Should().BeNull();
        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(15));
    }

    [Fact]
    public async Task Missing_programs_throw_for_the_action_to_report()
    {
        var act = () => _launcher.RunAsync(
            new ProcessRunRequest("halodesk-no-such-tool-xyz", [], null, TimeSpan.FromSeconds(5)),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<System.ComponentModel.Win32Exception>();
    }
}
