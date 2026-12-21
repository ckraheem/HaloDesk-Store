using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary>Shared behavior of the capture actions: they always run and report failures as results.</summary>
public abstract class CaptureAction : IRadialAction
{
    private readonly SnapService _snap;

    internal CaptureAction(SnapService snap) => _snap = snap;

    /// <inheritdoc />
    public abstract string Id { get; }

    /// <inheritdoc />
    public abstract string Title { get; }

    /// <inheritdoc />
    public abstract string Icon { get; }

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        try
        {
            var error = await CaptureAsync(_snap, context, args, ct).ConfigureAwait(false);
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
            return ActionResult.Fail($"Screenshot failed: {ex.Message}");
        }
    }

    /// <summary>Runs the capture.</summary>
    /// <param name="snap">Capture service.</param>
    /// <param name="context">Context captured before the ring opened.</param>
    /// <param name="args">Ring item arguments.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success or cancel, otherwise an error message.</returns>
    private protected abstract Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct);
}
