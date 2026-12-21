namespace HaloDesk.Core.Platform;

/// <summary>Starts processes, documents, folders and URLs. Arguments are always passed as a list, never concatenated.</summary>
public interface IProcessLauncher
{
    /// <summary>Starts the request and returns immediately.</summary>
    /// <param name="request">What to start.</param>
    /// <exception cref="OperationCanceledException">The user declined the administrator (UAC) prompt.</exception>
    void Start(ProcessLaunchRequest request);

    /// <summary>
    /// Runs a program and waits for it to exit. With <see cref="ProcessRunRequest.CaptureOutput"/> it runs without a window and
    /// the last lines of its output are kept. Cancellation or the timeout kills it (and its child processes).
    /// </summary>
    /// <param name="request">What to run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="OperationCanceledException">The user declined the administrator (UAC) prompt.</exception>
    Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken ct);
}

/// <summary>Describes something to start.</summary>
/// <param name="FileName">Executable, document, folder or URL.</param>
/// <param name="Arguments">Arguments, each passed as one argument.</param>
/// <param name="WorkingDirectory">Optional working directory.</param>
/// <param name="UseShellExecute">Whether to start through the shell (needed for documents, folders, URLs and App Paths names).</param>
/// <param name="RunAsAdministrator">Whether to start elevated (<c>runas</c>; Windows shows the UAC prompt). Implies the shell.</param>
public sealed record ProcessLaunchRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null,
    bool UseShellExecute = true,
    bool RunAsAdministrator = false);

/// <summary>Describes a program to run to completion.</summary>
/// <param name="FileName">Executable (a full path or a name found on <c>PATH</c>).</param>
/// <param name="Arguments">Arguments, each passed as one argument.</param>
/// <param name="WorkingDirectory">Optional working directory.</param>
/// <param name="Timeout">Longest it may run.</param>
/// <param name="CaptureOutput">Run without a window and keep the last lines of standard output and error.</param>
/// <param name="RunAsAdministrator">Run elevated (output cannot be captured then).</param>
public sealed record ProcessRunRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory,
    TimeSpan Timeout,
    bool CaptureOutput = true,
    bool RunAsAdministrator = false);

/// <summary>How a run ended.</summary>
/// <param name="ExitCode">Exit code, or <see langword="null"/> if it was killed.</param>
/// <param name="TimedOut">Whether it was killed because it ran past the timeout.</param>
/// <param name="LastLines">The last few non-empty output lines (empty unless output was captured). Never log these.</param>
public sealed record ProcessRunResult(int? ExitCode, bool TimedOut, IReadOnlyList<string> LastLines);
