using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>snippet.paste</c>: puts a snippet on the clipboard and sends Ctrl+V to the window that had focus before the ring opened.
/// The host restores that focus before running the action. Args: <c>text</c>.
/// </summary>
public sealed class SnippetPasteAction : IRadialAction
{
    private const int VirtualKeyV = 'V';

    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;

    /// <summary>Initializes a new instance of the <see cref="SnippetPasteAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    public SnippetPasteAction(IClipboardService clipboard, IInputSimulator input)
    {
        _clipboard = clipboard;
        _input = input;
    }

    /// <inheritdoc />
    public string Id => "snippet.paste";

    /// <inheritdoc />
    public string Title => "Paste snippet";

    /// <inheritdoc />
    public string Icon => "\uE77F";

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

            if (!await _clipboard.SetTextAsync(text, ct).ConfigureAwait(false))
            {
                return ActionResult.Fail("The clipboard is busy. Try again.");
            }

            return _input.SendShortcut(KeyModifiers.Control, VirtualKeyV)
                ? ActionResult.Ok
                : new ActionResult(false, "The snippet is on the clipboard, but Windows blocked the paste keystroke. Press Ctrl+V.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not paste the snippet: {ex.Message}");
        }
    }
}
