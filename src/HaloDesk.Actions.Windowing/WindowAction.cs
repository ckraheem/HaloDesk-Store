using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary>
/// Shared behavior of the Window Commander actions: they act on the window that was in front when the ring opened (focus is
/// restored to it before they run) and turn every failure into a result with a readable message.
/// </summary>
public abstract class WindowAction : IRadialAction
{
    /// <summary>Message for windows of apps running as administrator.</summary>
    public const string ElevatedMessage = "That window belongs to an app running as administrator, so Windows does not let HaloDesk change it.";

    /// <summary>Message when there is no window to act on.</summary>
    public const string NoWindowMessage = "Click into a window first, then open the ring.";

    /// <summary>Initializes a new instance of the <see cref="WindowAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    protected WindowAction(IWindowManager windows) => Windows = windows;

    /// <inheritdoc />
    public abstract string Id { get; }

    /// <inheritdoc />
    public abstract string Title { get; }

    /// <inheritdoc />
    public abstract string Icon { get; }

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <summary>Gets the window manager.</summary>
    protected IWindowManager Windows { get; }

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => context is { ForegroundHwnd: not 0 };

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        try
        {
            return Task.FromResult(Windows.GetWindow(context.ForegroundHwnd) is { } window
                ? Execute(window, args)
                : ActionResult.Fail(NoWindowMessage));
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"{Title} failed: {ex.Message}"));
        }
    }

    /// <summary>Maps a window operation's outcome to a result.</summary>
    /// <param name="result">Outcome.</param>
    /// <param name="success">Result on success.</param>
    /// <returns>The action result.</returns>
    protected ActionResult ToResult(WindowOpResult result, ActionResult success) => result switch
    {
        WindowOpResult.Ok => success,
        WindowOpResult.NotFound => ActionResult.Fail("That window has closed."),
        WindowOpResult.AccessDenied => ActionResult.Fail(ElevatedMessage),
        _ => ActionResult.Fail($"Windows did not allow \"{Title}\" for that window."),
    };

    /// <summary>Runs the action on <paramref name="window"/>.</summary>
    /// <param name="window">The target window.</param>
    /// <param name="args">Ring item arguments.</param>
    /// <returns>The result.</returns>
    protected abstract ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args);
}
