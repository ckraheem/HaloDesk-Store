using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Focus;

namespace HaloDesk.Actions.Focus;

/// <summary>
/// <c>focus.start</c>: starts a focus session of <c>focusMinutes</c> (or the <c>minutes</c> argument), followed by a break of
/// <c>breakMinutes</c> (or <c>break</c>). Greyed out while a session or break runs.
/// </summary>
public sealed class FocusStartAction : IRadialAction
{
    private readonly IFocusTimer _timer;
    private readonly IConfigStore _config;

    /// <summary>Initializes a new instance of the <see cref="FocusStartAction"/> class.</summary>
    /// <param name="timer">Focus timer.</param>
    /// <param name="config">Settings.</param>
    public FocusStartAction(IFocusTimer timer, IConfigStore config)
    {
        _timer = timer;
        _config = config;
    }

    /// <inheritdoc />
    public string Id => "focus.start";

    /// <inheritdoc />
    public string Title => "Start focus";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => _timer.Snapshot.Phase == FocusPhase.Idle;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(args);
        var settings = _config.Settings;
        if (!TryMinutes(args, "minutes", settings.FocusMinutes, 1, 180, out var minutes)
            || !TryMinutes(args, "break", settings.BreakMinutes, 0, 60, out var breakMinutes))
        {
            return Task.FromResult(ActionResult.Fail("\"minutes\" must be 1–180 and \"break\" 0–60."));
        }

        _timer.StartFocus(TimeSpan.FromMinutes(minutes), TimeSpan.FromMinutes(breakMinutes));
        var message = breakMinutes > 0
            ? string.Create(CultureInfo.InvariantCulture, $"Focus for {minutes} min, then a {breakMinutes} min break")
            : string.Create(CultureInfo.InvariantCulture, $"Focus for {minutes} min");
        return Task.FromResult(new ActionResult(true, message));
    }

    private static bool TryMinutes(IReadOnlyDictionary<string, string> args, string key, int fallback, int min, int max, out int minutes)
    {
        var text = ActionArgs.Get(args, key);
        if (text is null)
        {
            minutes = fallback;
            return true;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out minutes) && minutes >= min && minutes <= max;
    }
}
