using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Clipboard;

/// <summary>
/// <c>sql.editQuery</c>: opens a <c>sql.lookup</c> query file (arg <c>queryFile</c>, e.g. <c>customer.sql</c>) in its default
/// editor, normally SSMS, writing the built-in sample first if the file doesn't exist yet. Without <c>queryFile</c> it opens
/// the queries folder.
/// </summary>
public sealed class SqlEditQueryAction : IRadialAction
{
    private readonly SqlQueryFolder _queries;
    private readonly IProcessLauncher _launcher;

    /// <summary>Initializes a new instance of the <see cref="SqlEditQueryAction"/> class.</summary>
    /// <param name="queries">Query folder.</param>
    /// <param name="launcher">Starts the editor.</param>
    public SqlEditQueryAction(SqlQueryFolder queries, IProcessLauncher launcher)
    {
        _queries = queries;
        _launcher = launcher;
    }

    /// <inheritdoc />
    public string Id => "sql.editQuery";

    /// <inheritdoc />
    public string Title => "Edit lookup query";

    /// <inheritdoc />
    public string Icon => "\uE70F";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            string target;
            if (ActionArgs.Get(args, "queryFile") is { } file)
            {
                target = await _queries.EnsureAsync(file, ct).ConfigureAwait(false);
                if (!File.Exists(target))
                {
                    return ActionResult.Fail($"Query file not found: {Path.GetFileName(target)}.");
                }
            }
            else
            {
                Directory.CreateDirectory(_queries.Directory);
                target = _queries.Directory;
            }

            _launcher.Start(new ProcessLaunchRequest(target, []));
            return ActionResult.Ok;
        }
        catch (OperationCanceledException)
        {
            return ActionResult.Ok;
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Couldn't open the query: {ex.GetType().Name}.");
        }
    }
}
