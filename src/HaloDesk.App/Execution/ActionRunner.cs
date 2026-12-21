using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using HaloDesk.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;

namespace HaloDesk.App.Execution;

/// <summary>Runs an action: confirm if needed, restore focus to the original window, execute off the UI thread, report via toast.</summary>
internal sealed partial class ActionRunner
{
    private readonly IConfirmationService _confirmation;
    private readonly IFocusService _focus;
    private readonly IToastService _toast;
    private readonly ILogger<ActionRunner> _logger;

    public ActionRunner(IConfirmationService confirmation, IFocusService focus, IToastService toast, ILogger<ActionRunner> logger)
    {
        _confirmation = confirmation;
        _focus = focus;
        _toast = toast;
        _logger = logger;
    }

    /// <summary>Runs <paramref name="action"/>. Never throws.</summary>
    /// <param name="action">The action.</param>
    /// <param name="args">Arguments from the ring item.</param>
    /// <param name="context">Context captured before the ring opened.</param>
    /// <returns>A task that completes when the action has finished.</returns>
    public async Task RunAsync(IRadialAction action, IReadOnlyDictionary<string, string> args, ActionContext context)
    {
        try
        {
            // Declining runs nothing: the action is never called (AGENTS.md §7).
            if (ConfirmationPolicy.For(action, context, args) is { } prompt
                && !await _confirmation.ConfirmAsync(prompt).ConfigureAwait(true))
            {
                LogDeclined(_logger, action.Id);
                await _focus.RestoreAsync(context.ForegroundHwnd, CancellationToken.None).ConfigureAwait(true);
                return;
            }

            // Paste and keystroke actions need the original window focused (AGENTS.md §5).
            await _focus.RestoreAsync(context.ForegroundHwnd, CancellationToken.None).ConfigureAwait(true);

            var result = await Task.Run(() => action.ExecuteAsync(context, args, CancellationToken.None)).ConfigureAwait(true);
            LogResult(_logger, action.Id, result.Success);
            if (!result.Success)
            {
                _toast.Show(result.Message ?? $"{action.Title} failed.", ToastKind.Error);
            }
            else if (!string.IsNullOrEmpty(result.Message))
            {
                _toast.Show(result.Message, ToastKind.Success);
            }
        }
#pragma warning disable CA1031 // Actions should catch their own exceptions; this guards against ones that do not.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailed(_logger, ex, action.Id);
            _toast.Show($"{action.Title} failed unexpectedly.", ToastKind.Error);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Action {ActionId} finished (success: {Success})")]
    private static partial void LogResult(ILogger logger, string actionId, bool success);

    [LoggerMessage(Level = LogLevel.Information, Message = "Action {ActionId} declined by the user")]
    private static partial void LogDeclined(ILogger logger, string actionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Action {ActionId} threw")]
    private static partial void LogFailed(ILogger logger, Exception ex, string actionId);
}
