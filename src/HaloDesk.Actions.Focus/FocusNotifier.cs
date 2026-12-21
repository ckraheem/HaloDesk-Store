using System.Globalization;
using HaloDesk.Core.Config;
using HaloDesk.Core.Focus;
using HaloDesk.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Focus;

/// <summary>Shows a toast when a focus session or break ends, and appends completed sessions to the optional local log.</summary>
public sealed partial class FocusNotifier : IDisposable
{
    private readonly IFocusTimer _timer;
    private readonly IToastService _toast;
    private readonly IConfigStore _config;
    private readonly string _logPath;
    private readonly ILogger<FocusNotifier> _logger;
    private bool _started;

    /// <summary>Initializes a new instance of the <see cref="FocusNotifier"/> class.</summary>
    /// <param name="timer">Focus timer.</param>
    /// <param name="toast">Toasts.</param>
    /// <param name="config">Settings (<c>focusLog</c>).</param>
    /// <param name="logPath">CSV log path.</param>
    /// <param name="logger">Logger.</param>
    public FocusNotifier(IFocusTimer timer, IToastService toast, IConfigStore config, string logPath, ILogger<FocusNotifier> logger)
    {
        _timer = timer;
        _toast = toast;
        _config = config;
        _logPath = logPath;
        _logger = logger;
    }

    /// <summary>Starts listening. Call once at startup.</summary>
    public void Start()
    {
        if (!_started)
        {
            _started = true;
            _timer.Completed += OnCompleted;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _timer.Completed -= OnCompleted;

    private void OnCompleted(object? sender, FocusCompletion e)
    {
        if (e.Phase == FocusPhase.Focus)
        {
            var minutes = (int)Math.Round(e.Planned.TotalMinutes);
            var message = e.NextBreak > TimeSpan.Zero
                ? string.Create(CultureInfo.InvariantCulture, $"Focus session done ({minutes} min). Take a {(int)Math.Round(e.NextBreak.TotalMinutes)} min break.")
                : string.Create(CultureInfo.InvariantCulture, $"Focus session done ({minutes} min).");
            _toast.Show(message, ToastKind.Success);
            LogSession(e);
        }
        else
        {
            _toast.Show("Break over. Ready for the next focus session?", ToastKind.Info);
        }
    }

    private void LogSession(FocusCompletion e)
    {
        LogCompleted(_logger, e.Planned.TotalMinutes);
        if (!_config.Settings.FocusLog)
        {
            return;
        }

        try
        {
            FocusLog.Append(_logPath, e);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogWriteFailed(_logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Focus session of {Minutes} min completed")]
    private static partial void LogCompleted(ILogger logger, double minutes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the focus log")]
    private static partial void LogWriteFailed(ILogger logger, Exception ex);
}
