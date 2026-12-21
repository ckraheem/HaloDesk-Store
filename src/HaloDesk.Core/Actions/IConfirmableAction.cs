namespace HaloDesk.Core.Actions;

/// <summary>
/// Optional extension of <see cref="IRadialAction"/> for actions whose need for confirmation depends on the ring item's
/// arguments (for example <c>cmd.run</c> with <c>"confirm": "false"</c>) and that can say exactly what they are about to do.
/// <see cref="IRadialAction.RequiresConfirmation"/> stays the conservative answer when the arguments are not known.
/// </summary>
public interface IConfirmableAction : IRadialAction
{
    /// <summary>Decides whether these arguments need the user's confirmation.</summary>
    /// <param name="args">Ring item arguments.</param>
    /// <returns><see langword="true"/> to ask first.</returns>
    bool NeedsConfirmation(IReadOnlyDictionary<string, string> args);

    /// <summary>Describes what will run, for the confirm bubble.</summary>
    /// <param name="context">Captured context.</param>
    /// <param name="args">Ring item arguments.</param>
    /// <returns>The prompt.</returns>
    ConfirmationPrompt Describe(ActionContext context, IReadOnlyDictionary<string, string> args);
}

/// <summary>What the confirm bubble shows.</summary>
/// <param name="Title">Headline, e.g. <c>Run "git pull"?</c>.</param>
/// <param name="Detail">The exact command line or target, shown in a monospace font.</param>
/// <param name="Elevated">Whether it runs as administrator (shows a shield and "Run as administrator").</param>
public sealed record ConfirmationPrompt(string Title, string? Detail = null, bool Elevated = false);

/// <summary>Decides whether and how to confirm an action before it runs.</summary>
public static class ConfirmationPolicy
{
    /// <summary>Gets the prompt to show before running <paramref name="action"/>, or <see langword="null"/> if it may run straight away.</summary>
    /// <param name="action">The action.</param>
    /// <param name="context">Captured context.</param>
    /// <param name="args">Ring item arguments.</param>
    /// <returns>The prompt, or <see langword="null"/>.</returns>
    public static ConfirmationPrompt? For(IRadialAction action, ActionContext context, IReadOnlyDictionary<string, string> args)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(args);
        if (action is IConfirmableAction confirmable)
        {
            return confirmable.NeedsConfirmation(args) ? confirmable.Describe(context, args) : null;
        }

        return action.RequiresConfirmation ? new ConfirmationPrompt($"Run \"{action.Title}\"?") : null;
    }
}
