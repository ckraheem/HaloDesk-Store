using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary><c>launch.path</c>: opens a file with its default app, or a folder in Explorer. Args: <c>path</c>.</summary>
public sealed class LaunchPathAction : IRadialAction
{
    private readonly IProcessLauncher _launcher;

    /// <summary>Initializes a new instance of the <see cref="LaunchPathAction"/> class.</summary>
    /// <param name="launcher">Process launcher.</param>
    public LaunchPathAction(IProcessLauncher launcher) => _launcher = launcher;

    /// <inheritdoc />
    public string Id => "launch.path";

    /// <inheritdoc />
    public string Title => "Open file or folder";

    /// <inheritdoc />
    public string Icon => "\uE8B7";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var raw = ActionArgs.Get(args, "path");
            if (raw is null)
            {
                return Task.FromResult(ActionResult.Fail("No path is configured for this slice."));
            }

            var path = Environment.ExpandEnvironmentVariables(raw);
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                return Task.FromResult(ActionResult.Fail($"Not found: {path}"));
            }

            _launcher.Start(new ProcessLaunchRequest(path, []));
            return Task.FromResult(ActionResult.Ok);
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"Could not open the path: {ex.Message}"));
        }
    }
}
