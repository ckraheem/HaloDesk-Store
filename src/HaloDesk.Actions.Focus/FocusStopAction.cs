using HaloDesk.Core.Actions;
using HaloDesk.Core.Focus;

namespace HaloDesk.Actions.Focus;

/// <summary><c>focus.stop</c>: ends the running session or break early (not logged as completed).</summary>
public sealed class FocusStopAction : IRadialAction
{
    private readonly IFocusTimer _timer;

    /// <summary>Initializes a new instance of the <see cref="FocusStopAction"/> class.</summary>
    /// <param name="timer">Focus timer.</param>
    public FocusStopAction(IFocusTimer timer) => _timer = timer;

    /// <inheritdoc />
    public string Id => "focus.stop";

    /// <inheritdoc />
    public string Title => "Stop";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => _timer.Snapshot.Phase != FocusPhase.Idle;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var phase = _timer.Snapshot.Phase;
        return Task.FromResult(_timer.Cancel()
            ? new ActionResult(true, phase == FocusPhase.Break ? "Break ended" : "Focus session stopped")
            : ActionResult.Fail("No focus session is running."));
    }
}
