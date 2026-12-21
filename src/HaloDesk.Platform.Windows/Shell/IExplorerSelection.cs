namespace HaloDesk.Platform.Windows.Shell;

/// <summary>Reads the files selected in the foreground Explorer window or on the Desktop.</summary>
public interface IExplorerSelection
{
    /// <summary>Gets a value indicating whether <paramref name="windowClass"/> is an Explorer window or the Desktop.</summary>
    /// <param name="windowClass">Window class name of the foreground window.</param>
    /// <returns><see langword="true"/> for <c>CabinetWClass</c>, <c>ExploreWClass</c>, <c>Progman</c> and <c>WorkerW</c>.</returns>
    bool IsShellWindow(string windowClass);

    /// <summary>
    /// Returns the file-system paths selected in <paramref name="hwnd"/> (an Explorer window or the Desktop).
    /// Gives up after <paramref name="timeout"/> and returns an empty list; never throws.
    /// </summary>
    /// <param name="hwnd">Foreground window handle.</param>
    /// <param name="windowClass">Its window class.</param>
    /// <param name="timeout">Maximum time to wait for Explorer.</param>
    /// <returns>Selected paths; empty if none, not a shell window, or timed out.</returns>
    Task<IReadOnlyList<string>> GetSelectedFilesAsync(nint hwnd, string windowClass, TimeSpan timeout);

    /// <summary>Finds the file or folder under a screen point in an Explorer window or on the Desktop.</summary>
    /// <param name="hwnd">The Explorer or Desktop window.</param>
    /// <param name="windowClass">Its window class.</param>
    /// <param name="x">Screen X in physical pixels.</param>
    /// <param name="y">Screen Y in physical pixels.</param>
    /// <param name="timeout">How long to wait for the shell.</param>
    /// <returns>The item's path, or <see langword="null"/> if the point is not on a file-system item.</returns>
    Task<string?> GetItemAtAsync(nint hwnd, string windowClass, int x, int y, TimeSpan timeout);
}
