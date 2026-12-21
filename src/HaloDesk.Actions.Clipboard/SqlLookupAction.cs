using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Clipboard;

/// <summary>
/// <c>sql.lookup</c>: copies the selected value (a customer number in a query window or a results grid), fills it into a saved
/// query and pastes the query into a new query window, ready to run with F5. Nothing is run. Args: <c>query</c> (with
/// <c>{value}</c>, <c>{text}</c> or <c>{values}</c>, see <see cref="SqlLookupTemplate"/>) or <c>queryFile</c> (a <c>.sql</c> file in
/// <see cref="SqlQueryFolder"/>, read each time); <c>source</c> = <c>selection</c>
/// (default) or <c>clipboard</c>; <c>newQuery</c> = <c>false</c> pastes at the cursor instead of opening a new window (Ctrl+N);
/// <c>pattern</c> = a regular expression the value must match.
/// </summary>
public sealed class SqlLookupAction : IRadialAction
{
    private const int VirtualKeyV = 'V';
    private const int VirtualKeyN = 'N';

    /// <summary>Time SSMS needs to open and focus a new query window after Ctrl+N.</summary>
    private static readonly TimeSpan NewWindowWait = TimeSpan.FromMilliseconds(900);

    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;
    private readonly SqlQueryFolder? _queries;

    /// <summary>Initializes a new instance of the <see cref="SqlLookupAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input.</param>
    /// <param name="queries">Folder for <c>queryFile</c>; without it only <c>query</c> works.</param>
    public SqlLookupAction(IClipboardService clipboard, IInputSimulator input, SqlQueryFolder? queries = null)
    {
        _clipboard = clipboard;
        _input = input;
        _queries = queries;
    }

    /// <inheritdoc />
    public string Id => "sql.lookup";

    /// <inheritdoc />
    public string Title => "Look up";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var template = ActionArgs.Get(args, "query");
            if (template is null && ActionArgs.Get(args, "queryFile") is { } file && _queries is not null)
            {
                var (query, error) = await _queries.ReadAsync(file, ct).ConfigureAwait(false);
                if (query is null)
                {
                    return ActionResult.Fail(error!);
                }

                template = query;
            }

            if (template is null)
            {
                return ActionResult.Fail("No \"query\" or \"queryFile\" is configured for this slice.");
            }

            var fromClipboard = string.Equals(ActionArgs.Get(args, "source"), "clipboard", StringComparison.OrdinalIgnoreCase);
            var copied = fromClipboard
                ? await _clipboard.GetTextAsync(ct).ConfigureAwait(false)
                : await SelectionCopy.CopySelectionAsync(_clipboard, _input, ct).ConfigureAwait(false);
            if (copied is null)
            {
                return ActionResult.Fail("Select a value first.");
            }

            var filled = SqlLookupTemplate.Fill(template, copied, ActionArgs.Get(args, "pattern"));
            if (!filled.Success)
            {
                return ActionResult.Fail(filled.Error!);
            }

            if (!await _clipboard.SetTextAsync(filled.Output!, ct).ConfigureAwait(false))
            {
                return ActionResult.Fail("The clipboard is busy. Try again.");
            }

            if (!string.Equals(ActionArgs.Get(args, "newQuery"), "false", StringComparison.OrdinalIgnoreCase))
            {
                if (!_input.SendShortcut(KeyModifiers.Control, VirtualKeyN))
                {
                    return new ActionResult(false, "The query is on the clipboard, but Windows blocked Ctrl+N. Open a query window and press Ctrl+V.");
                }

                await Task.Delay(NewWindowWait, ct).ConfigureAwait(false);
            }

            return _input.SendShortcut(KeyModifiers.Control, VirtualKeyV)
                ? new ActionResult(true, "Query ready: press F5 to run it")
                : new ActionResult(false, "The query is on the clipboard, but Windows blocked the paste. Press Ctrl+V.");
        }
        catch (OperationCanceledException)
        {
            return ActionResult.Ok;
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Look up failed: {ex.GetType().Name}.");
        }
    }
}
