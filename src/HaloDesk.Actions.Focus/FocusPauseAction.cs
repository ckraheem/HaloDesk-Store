using HaloDesk.Core.Actions;
using HaloDesk.Core.Focus;

namespace HaloDesk.Actions.Focus;

/// <summary><c>focus.pause</c>: pauses or resumes the running session or break. Its title and icon follow the state.</summary>
public sealed class FocusPauseAction : IRadialAction
{
    private readonly IFocusTimer _timer;

    /// <summary>Initializes a new instance of the <see cref="FocusPauseAction"/> class.</summary>
    /// <param name="timer">Focus timer.</param>
    public FocusPauseAction(IFocusTimer timer) => _timer = timer;

    /// <inheritdoc />
    public string Id => "focus.pause";

    /// <inheritdoc />
    public string Title => _timer.Snapshot.IsPaused ? "Resume" : "Pause";

    /// <inheritdoc />
    public string Icon => _timer.Snapshot.IsPaused ? "" : "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => _timer.Snapshot.Phase != FocusPhase.Idle;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        if (_timer.Pause())
        {
            return Task.FromResult(new ActionResult(true, $"Paused with {_timer.Snapshot.RemainingText} left"));
        }

        return Task.FromResult(_timer.Unpause()
            ? new ActionResult(true, $"Resumed: {_timer.Snapshot.RemainingText} left")
            : ActionResult.Fail("No focus session is running."));
    }
}
