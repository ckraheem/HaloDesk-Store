using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary><c>files.showInFolder</c>: opens Explorer with the selected files highlighted.</summary>
public sealed class FilesShowInFolderAction : IRadialAction
{
    private readonly IShellService _shell;

    /// <summary>Initializes a new instance of the <see cref="FilesShowInFolderAction"/> class.</summary>
    /// <param name="shell">Shell service.</param>
    public FilesShowInFolderAction(IShellService shell) => _shell = shell;

    /// <inheritdoc />
    public string Id => "files.showInFolder";

    /// <inheritdoc />
    public string Title => "Show in folder";

    /// <inheritdoc />
    public string Icon => "\uE838";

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

            return Task.FromResult(_shell.ShowInFolder(context.SelectedFiles)
                ? ActionResult.Ok
                : ActionResult.Fail("Explorer could not show the files."));
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"Could not show the files: {ex.Message}"));
        }
    }
}
