using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Clipboard.History;

/// <summary><c>clipboard.pasteHistory</c>: pastes a clipboard history entry into the previous window. Args: <c>id</c>.</summary>
public sealed class PasteHistoryAction : IRadialAction
{
    /// <summary>The action id.</summary>
    public const string ActionId = "clipboard.pasteHistory";

    private const int VirtualKeyV = 'V';

    private readonly ClipboardHistoryService _history;
    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;

    /// <summary>Initializes a new instance of the <see cref="PasteHistoryAction"/> class.</summary>
    /// <param name="history">History.</param>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    public PasteHistoryAction(ClipboardHistoryService history, IClipboardService clipboard, IInputSimulator input)
    {
        _history = history;
        _clipboard = clipboard;
        _input = input;
    }

    /// <inheritdoc />
    public string Id => ActionId;

    /// <inheritdoc />
    public string Title => "Paste from history";

    /// <inheritdoc />
    public string Icon => "\uE81C";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            if (ActionArgs.Get(args, "id") is not { } raw || !long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                return ActionResult.Fail("This slice has no clipboard entry.");
            }

            var text = _history.GetText(id);
            if (text is null)
            {
                return ActionResult.Fail("That clipboard entry was removed.");
            }

            if (!await _clipboard.SetTextAsync(text, ct).ConfigureAwait(false))
            {
                return ActionResult.Fail("The clipboard is busy. Try again.");
            }

            return _input.SendShortcut(KeyModifiers.Control, VirtualKeyV)
                ? ActionResult.Ok
                : new ActionResult(false, "The item is on the clipboard, but Windows blocked the paste. Press Ctrl+V.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not paste the item: {ex.GetType().Name}.");
        }
    }
}
