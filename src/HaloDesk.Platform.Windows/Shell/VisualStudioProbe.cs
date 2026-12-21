using System.Reflection;
using System.Runtime.InteropServices;
using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>
/// Asks Visual Studio for its solution: every running Visual Studio registers its automation object (DTE) in the Running
/// Object Table as <c>!VisualStudio.DTE.&lt;version&gt;:&lt;process id&gt;</c>. The entry whose process owns the window is
/// asked for <c>Solution.FullName</c>. Works for the current user without admin rights; a Visual Studio running as
/// administrator is not visible to a normal HaloDesk, and then the window title is used instead.
/// Runs on a dedicated STA thread with a timeout and releases every COM object it touches.
/// </summary>
public sealed partial class VisualStudioProbe : IVisualStudioProbe
{
    private const string DtePrefix = "!VisualStudio.DTE.";

    private readonly ILogger<VisualStudioProbe> _logger;

    /// <summary>Initializes a new instance of the <see cref="VisualStudioProbe"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public VisualStudioProbe(ILogger<VisualStudioProbe> logger) => _logger = logger;

    /// <inheritdoc />
    public async Task<string?> GetSolutionPathAsync(nint hwnd, TimeSpan timeout)
    {
        var processId = ProcessIdOf((HWND)hwnd);
        if (processId == 0)
        {
            return null;
        }

        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.TrySetResult(Read(processId));
            }
#pragma warning disable CA1031 // A busy or closing Visual Studio means "no answer"; it must never surface as a crash.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(_logger, ex);
                completion.TrySetResult(null);
            }
        })
        {
            IsBackground = true,
            Name = "HaloDesk Visual Studio solution",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            return await completion.Task.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The STA thread finishes (and releases its COM objects) on its own; we just stop waiting.
            LogTimedOut(_logger, timeout.TotalMilliseconds);
            return null;
        }
    }

    private static unsafe uint ProcessIdOf(HWND hwnd)
    {
        uint processId = 0;
        _ = PInvoke.GetWindowThreadProcessId(hwnd, &processId);
        return processId;
    }

    private static unsafe string? Read(uint processId)
    {
        var suffix = ":" + processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        PInvoke.GetRunningObjectTable(0, out var table).ThrowOnFailure();
        IEnumMoniker? monikers = null;
        IBindCtx? bindContext = null;
        try
        {
            table.EnumRunning(out monikers);
            PInvoke.CreateBindCtx(0, out bindContext).ThrowOnFailure();
            var one = new IMoniker[1];
            while (true)
            {
                uint fetched = 0;
                if (monikers.Next(1, one, &fetched).Value != 0 || fetched == 0) // S_FALSE: no more entries
                {
                    return null;
                }

                var moniker = one[0];
                try
                {
                    if (!IsVisualStudioOf(moniker, bindContext, suffix))
                    {
                        continue;
                    }

                    table.GetObject(moniker, out var dte);
                    try
                    {
                        return SolutionPath(dte);
                    }
                    finally
                    {
                        Release(dte);
                    }
                }
                finally
                {
                    Release(moniker);
                }
            }
        }
        finally
        {
            Release(bindContext);
            Release(monikers);
            Release(table);
        }
    }

    private static unsafe bool IsVisualStudioOf(IMoniker moniker, IBindCtx bindContext, string suffix)
    {
        PWSTR name = default;
        try
        {
            moniker.GetDisplayName(bindContext, null, &name);
            var text = name.ToString();
            return text.StartsWith(DtePrefix, StringComparison.Ordinal) && text.EndsWith(suffix, StringComparison.Ordinal);
        }
        finally
        {
            if (name.Value is not null)
            {
                PInvoke.CoTaskMemFree(name.Value);
            }
        }
    }

    // DTE is late-bound (IDispatch): DTE.Solution.FullName. Empty when no solution is open.
    private static string? SolutionPath(object dte)
    {
        var solution = dte.GetType().InvokeMember("Solution", BindingFlags.GetProperty, null, dte, null, System.Globalization.CultureInfo.InvariantCulture);
        if (solution is null)
        {
            return null;
        }

        try
        {
            return solution.GetType().InvokeMember("FullName", BindingFlags.GetProperty, null, solution, null, System.Globalization.CultureInfo.InvariantCulture) is string { Length: > 0 } path
                ? path
                : null;
        }
        finally
        {
            Release(solution);
        }
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not ask Visual Studio for its solution")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Visual Studio did not answer within {Milliseconds} ms")]
    private static partial void LogTimedOut(ILogger logger, double milliseconds);
}
