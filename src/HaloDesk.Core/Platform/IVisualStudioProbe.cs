namespace HaloDesk.Core.Platform;

/// <summary>Asks a running Visual Studio which solution it has open.</summary>
public interface IVisualStudioProbe
{
    /// <summary>Gets the full path of the solution open in the Visual Studio that owns a window.</summary>
    /// <param name="hwnd">A Visual Studio main window.</param>
    /// <param name="timeout">Longest to wait (a busy Visual Studio may not answer).</param>
    /// <returns>The <c>.sln</c> (or opened folder) path, or <see langword="null"/> if none is open or Visual Studio did not answer.</returns>
    Task<string?> GetSolutionPathAsync(nint hwnd, TimeSpan timeout);
}
