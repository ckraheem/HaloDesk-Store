using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>files.copyPaths</c>: copies the full paths of the selected files to the clipboard, one per line.
/// Args: <c>quote</c> = <c>true</c> wraps each path in double quotes.
/// </summary>
public sealed class FilesCopyPathsAction : IRadialAction
{
    private readonly IClipboardService _clipboard;

    /// <summary>Initializes a new instance of the <see cref="FilesCopyPathsAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    public FilesCopyPathsAction(IClipboardService clipboard) => _clipboard = clipboard;

    /// <inheritdoc />
    public string Id => "files.copyPaths";

    /// <inheritdoc />
    public string Title => "Copy path";

    /// <inheritdoc />
    public string Icon => "\uE8C8";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => context is { SelectedFiles.Count: > 0 };

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var files = context.SelectedFiles;
            if (files.Count == 0)
            {
                return ActionResult.Fail("Select files in Explorer first.");
            }

            var quote = string.Equals(ActionArgs.Get(args, "quote"), "true", StringComparison.OrdinalIgnoreCase);
            var text = string.Join("\r\n", files.Select(f => quote ? $"\"{f}\"" : f));
            if (!await _clipboard.SetTextAsync(text, ct).ConfigureAwait(false))
            {
                return ActionResult.Fail("The clipboard is busy. Try again.");
            }

            return new ActionResult(true, files.Count == 1
                ? "Copied the path"
                : string.Create(CultureInfo.InvariantCulture, $"Copied {files.Count} paths"));
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not copy the paths: {ex.Message}");
        }
    }
}
