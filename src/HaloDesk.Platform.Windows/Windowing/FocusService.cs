using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>
/// Restores focus with <c>SetForegroundWindow</c>, falling back to the <c>AttachThreadInput</c> workaround
/// when Windows' foreground lock refuses the request.
/// </summary>
public sealed partial class FocusService : IFocusService
{
    private static readonly TimeSpan ConfirmTimeout = TimeSpan.FromMilliseconds(250);
    private readonly ILogger<FocusService> _logger;

    /// <summary>Initializes a new instance of the <see cref="FocusService"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public FocusService(ILogger<FocusService> logger) => _logger = logger;

    /// <inheritdoc />
    public async Task<bool> RestoreAsync(nint hwnd, CancellationToken ct)
    {
        var target = (HWND)hwnd;
        if (target.IsNull || !PInvoke.IsWindow(target))
        {
            return false;
        }

        if (PInvoke.IsIconic(target))
        {
            PInvoke.ShowWindow(target, SHOW_WINDOW_CMD.SW_RESTORE);
        }

        if (!PInvoke.SetForegroundWindow(target))
        {
            ForceForeground(target);
        }

        var deadline = DateTime.UtcNow + ConfirmTimeout;
        while (PInvoke.GetForegroundWindow() != target)
        {
            if (DateTime.UtcNow > deadline)
            {
                LogRestoreFailed(_logger);
                return false;
            }

            await Task.Delay(10, ct).ConfigureAwait(true);
        }

        return true;
    }

    /// <inheritdoc />
    public bool BringToForeground(nint hwnd)
    {
        var target = (HWND)hwnd;
        if (PInvoke.GetForegroundWindow() == target)
        {
            return true;
        }

        if (!PInvoke.SetForegroundWindow(target))
        {
            ForceForeground(target);
        }

        return PInvoke.GetForegroundWindow() == target;
    }

    private static unsafe void ForceForeground(HWND target)
    {
        var current = PInvoke.GetCurrentThreadId();
        var foregroundThread = PInvoke.GetWindowThreadProcessId(PInvoke.GetForegroundWindow(), null);
        var targetThread = PInvoke.GetWindowThreadProcessId(target, null);

        var attachForeground = foregroundThread != 0 && foregroundThread != current;
        var attachTarget = targetThread != 0 && targetThread != current && targetThread != foregroundThread;
        try
        {
            if (attachForeground)
            {
                PInvoke.AttachThreadInput(current, foregroundThread, true);
            }

            if (attachTarget)
            {
                PInvoke.AttachThreadInput(current, targetThread, true);
            }

            PInvoke.BringWindowToTop(target);
            PInvoke.SetForegroundWindow(target);
        }
        finally
        {
            if (attachTarget)
            {
                PInvoke.AttachThreadInput(current, targetThread, false);
            }

            if (attachForeground)
            {
                PInvoke.AttachThreadInput(current, foregroundThread, false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not restore focus to the original window")]
    private static partial void LogRestoreFailed(ILogger logger);
}
