using HaloDesk.Core.Platform;

namespace HaloDesk.Core.Input;

/// <summary>Reads the text an action works on: the clipboard, or the selection in the app that had focus (copied with Ctrl+C).</summary>
public static class SelectionCopy
{
    /// <summary>Virtual-key code of C.</summary>
    private const int VirtualKeyC = 'C';

    /// <summary>How long apps get to answer Ctrl+C.</summary>
    private static readonly TimeSpan CopyWait = TimeSpan.FromMilliseconds(600);

    /// <summary>Gets a value indicating whether the <c>source</c> argument asks for the selection.</summary>
    /// <param name="args">Ring item arguments.</param>
    /// <returns><see langword="true"/> for <c>"source": "selection"</c>.</returns>
    public static bool WantsSelection(IReadOnlyDictionary<string, string> args) =>
        string.Equals(Actions.ActionArgs.Get(args, "source"), "selection", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads the clipboard text, or copies the selection first when <c>"source": "selection"</c>.</summary>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    /// <param name="args">Ring item arguments.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The text, or <see langword="null"/> if there is none.</returns>
    public static Task<string?> ReadAsync(IClipboardService clipboard, IInputSimulator input, IReadOnlyDictionary<string, string> args, CancellationToken ct) =>
        WantsSelection(args) ? CopySelectionAsync(clipboard, input, ct) : clipboard.GetTextAsync(ct);

    /// <summary>
    /// Copies the selection in the focused app and returns it. Waits for the clipboard to change (apps answer Ctrl+C a little
    /// later); if it never changes, the selection was the same text as before, which is fine.
    /// </summary>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The selected text, or <see langword="null"/> if the copy keystroke was blocked.</returns>
    public static async Task<string?> CopySelectionAsync(IClipboardService clipboard, IInputSimulator input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(input);
        var before = await clipboard.GetTextAsync(ct).ConfigureAwait(false);
        if (!input.SendShortcut(KeyModifiers.Control, VirtualKeyC))
        {
            return null;
        }

        var waited = TimeSpan.Zero;
        var step = TimeSpan.FromMilliseconds(40);
        while (waited < CopyWait)
        {
            await Task.Delay(step, ct).ConfigureAwait(false);
            waited += step;
            var now = await clipboard.GetTextAsync(ct).ConfigureAwait(false);
            if (now is not null && !string.Equals(now, before, StringComparison.Ordinal))
            {
                return now;
            }
        }

        return before;
    }
}
