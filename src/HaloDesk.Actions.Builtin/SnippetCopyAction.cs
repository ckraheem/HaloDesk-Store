using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary><c>snippet.copy</c>: puts a saved snippet on the clipboard. Args: <c>text</c>.</summary>
public sealed class SnippetCopyAction : IRadialAction
{
    private readonly IClipboardService _clipboard;

    /// <summary>Initializes a new instance of the <see cref="SnippetCopyAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    public SnippetCopyAction(IClipboardService clipboard) => _clipboard = clipboard;

    /// <inheritdoc />
    public string Id => "snippet.copy";

    /// <inheritdoc />
    public string Title => "Copy snippet";

    /// <inheritdoc />
    public string Icon => "\uE8C8";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            if (!args.TryGetValue("text", out var text) || text.Length == 0)
            {
                return ActionResult.Fail("No snippet text is configured for this slice.");
            }

            return await _clipboard.SetTextAsync(text, ct).ConfigureAwait(false)
                ? new ActionResult(true, "Copied to clipboard")
                : ActionResult.Fail("The clipboard is busy. Try again.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not copy the snippet: {ex.Message}");
        }
    }
}
