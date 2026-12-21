using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary><c>files.open</c>: opens each selected file with its default app (at most <see cref="MaxFiles"/>).</summary>
public sealed class FilesOpenAction : IRadialAction
{
    /// <summary>The most files opened at once, so a large selection cannot flood the desktop.</summary>
    public const int MaxFiles = 10;

    private readonly IProcessLauncher _launcher;

    /// <summary>Initializes a new instance of the <see cref="FilesOpenAction"/> class.</summary>
    /// <param name="launcher">Process launcher.</param>
    public FilesOpenAction(IProcessLauncher launcher) => _launcher = launcher;

    /// <inheritdoc />
    public string Id => "files.open";

    /// <inheritdoc />
    public string Title => "Open selected";

    /// <inheritdoc />
    public string Icon => "\uE8E5";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => context is { SelectedFiles.Count: > 0 };

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            if (context.SelectedFiles.Count == 0)
            {
                return Task.FromResult(ActionResult.Fail("Select files in Explorer first."));
            }

            if (context.SelectedFiles.Count > MaxFiles)
            {
                return Task.FromResult(ActionResult.Fail($"Select at most {MaxFiles} files to open them at once."));
            }

            foreach (var file in context.SelectedFiles)
            {
                ct.ThrowIfCancellationRequested();
                _launcher.Start(new ProcessLaunchRequest(file, []));
            }

            return Task.FromResult(ActionResult.Ok);
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"Could not open the files: {ex.Message}"));
        }
    }
}
