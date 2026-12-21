namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Moves keyboard focus between windows, working around the foreground lock.</summary>
public interface IFocusService
{
    /// <summary>Makes <paramref name="hwnd"/> the foreground window and waits until Windows confirms it.</summary>
    /// <param name="hwnd">Target window.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> if the window is in the foreground.</returns>
    Task<bool> RestoreAsync(nint hwnd, CancellationToken ct);

    /// <summary>Brings one of our own windows to the foreground immediately (no waiting).</summary>
    /// <param name="hwnd">Window handle.</param>
    /// <returns><see langword="true"/> if it is now the foreground window.</returns>
    bool BringToForeground(nint hwnd);
}
