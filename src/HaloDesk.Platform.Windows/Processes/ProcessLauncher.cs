using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using HaloDesk.Core.Platform;

namespace HaloDesk.Platform.Windows.Processes;

/// <summary>Starts processes with <see cref="ProcessStartInfo"/> and an argument list (never a concatenated command line).</summary>
public sealed class ProcessLauncher : IProcessLauncher
{
    private const int ErrorCancelled = 1223; // ERROR_CANCELLED: the UAC prompt was declined.
    private const int KeptLines = 20;

    /// <inheritdoc />
    public void Start(ProcessLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var info = new ProcessStartInfo(request.FileName)
        {
            UseShellExecute = request.UseShellExecute || request.RunAsAdministrator,
            WorkingDirectory = request.WorkingDirectory ?? string.Empty,
        };

        if (request.RunAsAdministrator)
        {
            // Only this child process is elevated; HaloDesk itself never is (AGENTS.md §7).
            info.Verb = "runas";
        }

        foreach (var argument in request.Arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = StartOrThrowDeclined(info);
    }

    /// <inheritdoc />
    public async Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var capture = request.CaptureOutput && !request.RunAsAdministrator;
        var info = new ProcessStartInfo(request.FileName)
        {
            UseShellExecute = request.RunAsAdministrator,
            WorkingDirectory = request.WorkingDirectory ?? string.Empty,
            CreateNoWindow = capture,
            RedirectStandardOutput = capture,
            RedirectStandardError = capture,
            RedirectStandardInput = capture, // A command waiting for input sees end-of-file instead of hanging.
        };

        if (capture)
        {
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
        }

        if (request.RunAsAdministrator)
        {
            info.Verb = "runas";
        }

        foreach (var argument in request.Arguments)
        {
            info.ArgumentList.Add(argument);
        }

        var lines = new LinkedList<string>();
        void Keep(string? line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            lock (lines)
            {
                lines.AddLast(line.TrimEnd());
                if (lines.Count > KeptLines)
                {
                    lines.RemoveFirst();
                }
            }
        }

        using var process = StartOrThrowDeclined(info) ?? throw new InvalidOperationException($"{request.FileName} did not start.");
        if (capture)
        {
            process.OutputDataReceived += (_, e) => Keep(e.Data);
            process.ErrorDataReceived += (_, e) => Keep(e.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.StandardInput.Close();
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(request.Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            return new ProcessRunResult(null, TimedOut: true, Snapshot(lines));
        }

        if (capture)
        {
            // Lets the asynchronous readers deliver the final lines.
            process.WaitForExit();
        }

        return new ProcessRunResult(process.ExitCode, TimedOut: false, Snapshot(lines));
    }

    private static Process? StartOrThrowDeclined(ProcessStartInfo info)
    {
        try
        {
            return Process.Start(info);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            throw new OperationCanceledException("The administrator prompt was declined.", ex);
        }
    }

    private static string[] Snapshot(LinkedList<string> lines)
    {
        lock (lines)
        {
            return [.. lines];
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Already exited, or elevated (a normal process cannot kill it).
        }
    }
}
