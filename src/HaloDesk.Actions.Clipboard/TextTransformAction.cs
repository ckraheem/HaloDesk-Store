using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;

namespace HaloDesk.Actions.Clipboard;

/// <summary>
/// Runs an <see cref="ITextTransform"/> on the clipboard text, puts the result on the clipboard and pastes it into the window
/// that had focus. Args: <c>source</c> = <c>selection</c> copies the selected text first (Ctrl+C), so a slice can format the SQL
/// selected in SSMS and paste it back over the selection; <c>output</c> = <c>paste</c> (default), <c>copy</c> (clipboard only,
/// with a toast; <c>"paste": "false"</c> means the same) or <c>view</c> (clipboard, and the result opens in the viewer).
/// </summary>
public sealed class TextTransformAction : IRadialAction
{
    private const int VirtualKeyV = 'V';

    private readonly ITextTransform _transform;
    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;
    private readonly IContentViewer? _viewer;

    /// <summary>Initializes a new instance of the <see cref="TextTransformAction"/> class.</summary>
    /// <param name="transform">The transform.</param>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    /// <param name="viewer">Viewer for <c>"output": "view"</c>, if the app has one.</param>
    public TextTransformAction(ITextTransform transform, IClipboardService clipboard, IInputSimulator input, IContentViewer? viewer = null)
    {
        _transform = transform;
        _clipboard = clipboard;
        _input = input;
        _viewer = viewer;
    }

    /// <inheritdoc />
    public string Id => _transform.Id;

    /// <inheritdoc />
    public string Title => _transform.Title;

    /// <inheritdoc />
    public string Icon => _transform.Icon;

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var input = !_transform.RequiresInput ? string.Empty : await SelectionCopy.ReadAsync(_clipboard, _input, args, ct).ConfigureAwait(false);
            if (input is null)
            {
                return ActionResult.Fail("The clipboard has no text.");
            }

            var result = _transform.Transform(input);
            if (!result.Success)
            {
                return ActionResult.Fail(result.Error ?? $"{Title} failed.");
            }

            if (!await _clipboard.SetTextAsync(result.Output!, ct).ConfigureAwait(false))
            {
                return ActionResult.Fail("The clipboard is busy. Try again.");
            }

            var output = ActionArgs.Get(args, "output")?.ToUpperInvariant()
                ?? (string.Equals(ActionArgs.Get(args, "paste"), "false", StringComparison.OrdinalIgnoreCase) ? "COPY" : "PASTE");
            switch (output)
            {
                case "COPY":
                    return new ActionResult(true, $"{Title}: copied to the clipboard");
                case "VIEW" when _viewer is not null:
                    var error = await _viewer.ShowAsync(new ViewerContent(Title, result.Output!), ct).ConfigureAwait(false);
                    return error is null ? ActionResult.Ok : new ActionResult(false, $"{Title}: copied to the clipboard. {error}");
                default:
                    return _input.SendShortcut(KeyModifiers.Control, VirtualKeyV)
                        ? ActionResult.Ok
                        : new ActionResult(false, $"{Title}: the result is on the clipboard, but Windows blocked the paste. Press Ctrl+V.");
            }
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"{Title} failed: {ex.GetType().Name}.");
        }
    }
}
