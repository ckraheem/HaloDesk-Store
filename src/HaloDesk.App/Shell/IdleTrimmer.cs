using System.Windows;
using System.Windows.Threading;
using HaloDesk.Platform.Windows.Processes;
using Microsoft.Extensions.Logging;

namespace HaloDesk.App.Shell;

/// <summary>
/// Trims memory once HaloDesk has been idle for a while after startup, the ring, or a window closing, so it sits in the tray
/// with a small footprint. Skipped while any HaloDesk window is visible.
/// </summary>
internal sealed partial class IdleTrimmer
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(20);

    private readonly ILogger<IdleTrimmer> _logger;
    private readonly DispatcherTimer _timer;

    public IdleTrimmer(ILogger<IdleTrimmer> logger)
    {
        _logger = logger;
        _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = IdleDelay };
        _timer.Tick += (_, _) => Trim();
    }

    /// <summary>(Re)starts the idle countdown.</summary>
    public void Schedule()
    {
        _timer.Stop();
        _timer.Start();
    }

    private void Trim()
    {
        _timer.Stop();
        if (Application.Current.Windows.Cast<Window>().Any(w => w.IsVisible && w.Left > -10000))
        {
            return; // Something is open (the warm-up overlay sits far off-screen); the next close schedules again.
        }

        var before = Environment.WorkingSet;
        ProcessMemory.TrimIdle();
        var after = Environment.WorkingSet;
        var heap = GC.GetTotalMemory(forceFullCollection: false);
        LogTrimmed(_logger, before / (1024 * 1024), after / (1024 * 1024), heap / (1024 * 1024));
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Idle trim: working set {BeforeMb} MB -> {AfterMb} MB, managed heap {HeapMb} MB")]
    private static partial void LogTrimmed(ILogger logger, long beforeMb, long afterMb, long heapMb);
}
