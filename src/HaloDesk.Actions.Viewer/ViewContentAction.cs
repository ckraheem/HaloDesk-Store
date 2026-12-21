using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;

namespace HaloDesk.Actions.Viewer;

/// <summary>
/// <c>view.content</c>: opens the clipboard text (or the selection, with <c>"source": "selection"</c>) in the viewer. Args:
/// <c>kind</c> = <c>auto</c> (default), <c>html</c>, <c>json</c>, <c>xml</c>, <c>markdown</c> or <c>text</c>. Rich content
/// copied from a browser, Outlook or Word is shown as rendered HTML when the plain text has no format of its own.
/// </summary>
public sealed class ViewContentAction : IRadialAction
{
    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;
    private readonly IContentViewer _viewer;

    /// <summary>Initializes a new instance of the <see cref="ViewContentAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input (to copy the selection).</param>
    /// <param name="viewer">Viewer.</param>
    public ViewContentAction(IClipboardService clipboard, IInputSimulator input, IContentViewer viewer)
    {
        _clipboard = clipboard;
        _input = input;
        _viewer = viewer;
    }

    /// <inheritdoc />
    public string Id => "view.content";

    /// <inheritdoc />
    public string Title => "View";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var text = await SelectionCopy.ReadAsync(_clipboard, _input, args, ct).ConfigureAwait(false);
            var html = await _clipboard.GetHtmlAsync(ct).ConfigureAwait(false);
            var title = ActionArgs.Get(args, "title") ?? (SelectionCopy.WantsSelection(args) ? "Selection" : "Clipboard");
            var content = Choose(title, text, html, ParseKind(ActionArgs.Get(args, "kind")));
            if (content is null)
            {
                return ActionResult.Fail("The clipboard has no text.");
            }

            var error = await _viewer.ShowAsync(content, ct).ConfigureAwait(false);
            return error is null ? ActionResult.Ok : ActionResult.Fail(error);
        }
        catch (OperationCanceledException)
        {
            return ActionResult.Ok;
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not open the viewer: {ex.GetType().Name}.");
        }
    }

    /// <summary>
    /// Picks what to show: the text in its own format, or the copied HTML when the text is plain (or HTML was asked for and the
    /// text is not HTML itself).
    /// </summary>
    /// <param name="title">Window title.</param>
    /// <param name="text">Clipboard text.</param>
    /// <param name="html">Clipboard HTML Format, if any.</param>
    /// <param name="kind">Requested kind.</param>
    /// <returns>The content, or <see langword="null"/> if there is nothing to show.</returns>
    internal static ViewerContent? Choose(string title, string? text, string? html, ContentKind kind)
    {
        var hasText = !string.IsNullOrWhiteSpace(text);
        if (kind == ContentKind.Html)
        {
            return hasText && ContentSniffer.Detect(text) == ContentKind.Html ? new ViewerContent(title, text!, kind)
                : html is not null ? new ViewerContent(title, html, kind)
                : hasText ? new ViewerContent(title, text!, kind) : null;
        }

        if (kind == ContentKind.Auto && html is not null && (!hasText || ContentSniffer.Detect(text) == ContentKind.Text))
        {
            return new ViewerContent(title, html, ContentKind.Html);
        }

        return hasText ? new ViewerContent(title, text!, kind) : null;
    }

    private static ContentKind ParseKind(string? value) =>
        Enum.TryParse<ContentKind>(value, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : ContentKind.Auto;
}
