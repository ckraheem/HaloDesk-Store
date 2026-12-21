using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>launch.app</c>: starts an application. Args: <c>path</c> (exe path or App Paths name such as <c>notepad</c>),
/// optional <c>arg1</c>…<c>argN</c> (each passed as one argument) and <c>workingDirectory</c>.
/// </summary>
public sealed class LaunchAppAction : IRadialAction
{
    private readonly IProcessLauncher _launcher;

    /// <summary>Initializes a new instance of the <see cref="LaunchAppAction"/> class.</summary>
    /// <param name="launcher">Process launcher.</param>
    public LaunchAppAction(IProcessLauncher launcher) => _launcher = launcher;

    /// <inheritdoc />
    public string Id => "launch.app";

    /// <inheritdoc />
    public string Title => "Launch app";

    /// <inheritdoc />
    public string Icon => "\uECAA";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var path = ActionArgs.Get(args, "path");
            if (path is null)
            {
                return Task.FromResult(ActionResult.Fail("No app path is configured for this slice."));
            }

            var workingDirectory = ActionArgs.Get(args, "workingDirectory");
            _launcher.Start(new ProcessLaunchRequest(
                Environment.ExpandEnvironmentVariables(path),
                ActionArgs.GetPositional(args),
                workingDirectory is null ? null : Environment.ExpandEnvironmentVariables(workingDirectory)));
            return Task.FromResult(ActionResult.Ok);
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"Could not start the app: {ex.Message}"));
        }
    }
}
