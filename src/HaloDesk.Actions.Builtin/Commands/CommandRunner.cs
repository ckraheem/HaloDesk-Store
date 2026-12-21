using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin.Commands;

/// <summary>Runs a command in the background with a cancellable progress toast and turns its exit into a result.</summary>
internal static class CommandRunner
{
    private const int MaxLineLength = 140;

    /// <summary>Runs <paramref name="request"/> and waits for it.</summary>
    /// <param name="launcher">Launcher.</param>
    /// <param name="toast">Toasts (for the progress toast).</param>
    /// <param name="label">Label such as <c>git pull</c>.</param>
    /// <param name="request">What to run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The result.</returns>
    public static async Task<ActionResult> RunAsync(IProcessLauncher launcher, IToastService toast, string label, ProcessRunRequest request, CancellationToken ct)
    {
        using var progress = toast.StartProgress($"Running {label}", 1);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, progress.Cancellation);
        try
        {
            var result = await launcher.RunAsync(request, linked.Token).ConfigureAwait(false);
            return Describe(label, result, request.Timeout);
        }
        catch (OperationCanceledException) when (progress.Cancellation.IsCancellationRequested)
        {
            return new ActionResult(true, $"{label} cancelled");
        }
        finally
        {
            progress.Close();
        }
    }

    /// <summary>Describes how a run ended: exit code and the last output line (which often says what happened).</summary>
    /// <param name="label">Label.</param>
    /// <param name="result">Run result.</param>
    /// <param name="timeout">The timeout that applied.</param>
    /// <returns>The action result.</returns>
    public static ActionResult Describe(string label, ProcessRunResult result, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(result);
        var last = result.LastLines.Count > 0 ? Shorten(result.LastLines[^1]) : null;
        if (result.TimedOut)
        {
            return ActionResult.Fail(string.Create(CultureInfo.InvariantCulture, $"{label} was stopped after {timeout.TotalSeconds:0} s (timeout)."));
        }

        if (result.ExitCode == 0)
        {
            return new ActionResult(true, last is null ? $"{label} finished" : $"{label} finished: {last}");
        }

        var failed = string.Create(CultureInfo.InvariantCulture, $"{label} failed (exit code {result.ExitCode})");
        return ActionResult.Fail(last is null ? failed : $"{failed}: {last}");
    }

    private static string Shorten(string line)
    {
        var trimmed = line.Trim();
        return trimmed.Length <= MaxLineLength ? trimmed : trimmed[..(MaxLineLength - 1)] + "…";
    }
}
