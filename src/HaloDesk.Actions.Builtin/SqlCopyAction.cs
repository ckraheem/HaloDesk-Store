using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>sql.copy</c>: copies a saved query to the clipboard, from <c>path</c> (a <c>.sql</c> file, e.g. one of your SSMS saved
/// queries) or inline <c>text</c>. The query is never logged or shown in a toast.
/// </summary>
public sealed class SqlCopyAction : IRadialAction
{
    /// <summary>Largest query file read.</summary>
    public const long MaxFileBytes = 1024 * 1024;

    private readonly IClipboardService _clipboard;

    /// <summary>Initializes a new instance of the <see cref="SqlCopyAction"/> class.</summary>
    /// <param name="clipboard">Clipboard.</param>
    public SqlCopyAction(IClipboardService clipboard) => _clipboard = clipboard;

    /// <inheritdoc />
    public string Id => "sql.copy";

    /// <inheritdoc />
    public string Title => "Copy query";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            string query;
            if (ActionArgs.Get(args, "path") is { } configured)
            {
                var path = Environment.ExpandEnvironmentVariables(configured);
                var file = new FileInfo(path);
                if (!file.Exists)
                {
                    return ActionResult.Fail($"The query file {path} does not exist. Check \"path\" in rings.json.");
                }

                if (file.Length > MaxFileBytes)
                {
                    return ActionResult.Fail($"{file.Name} is larger than 1 MB.");
                }

                // SSMS saves .sql files as UTF-8 or UTF-16 with a BOM; ReadAllText detects both.
                query = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            }
            else if (args.TryGetValue("text", out var text) && !string.IsNullOrEmpty(text))
            {
                query = text;
            }
            else
            {
                return ActionResult.Fail("Set \"path\" (a .sql file) or \"text\" for this slice.");
            }

            return await _clipboard.SetTextAsync(query, ct).ConfigureAwait(false)
                ? new ActionResult(true, "Query copied")
                : ActionResult.Fail("The clipboard is busy. Try again.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not copy the query: {ex.Message}");
        }
    }
}
