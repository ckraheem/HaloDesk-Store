namespace HaloDesk.Core.Actions;

/// <summary>A plugin that runs when a ring slice is picked. Implementations catch their own exceptions.</summary>
public interface IRadialAction
{
    /// <summary>Gets the stable identifier, e.g. <c>clipboard.formatJson</c>.</summary>
    string Id { get; }

    /// <summary>Gets the default display title.</summary>
    string Title { get; }

    /// <summary>Gets the Segoe Fluent Icons glyph, e.g. <c>"\uE8C8"</c>.</summary>
    string Icon { get; }

    /// <summary>Gets a value indicating whether the host must ask the user before running (destructive, elevated or external side effects).</summary>
    bool RequiresConfirmation { get; }

    /// <summary>Returns whether the action applies in this context. Must be fast and must not throw.</summary>
    /// <param name="context">The context captured before the ring opened.</param>
    /// <returns><see langword="true"/> if the slice should be shown.</returns>
    bool CanExecute(ActionContext context);

    /// <summary>Runs the action.</summary>
    /// <param name="context">The context captured before the ring opened.</param>
    /// <param name="args">Arguments from the ring definition.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The result to report to the user.</returns>
    Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct);
}
