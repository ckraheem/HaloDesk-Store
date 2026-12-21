namespace HaloDesk.Core.Platform;

/// <summary>Windows shell operations on files.</summary>
public interface IShellService
{
    /// <summary>Opens Explorer with the given files selected. Files in different folders open one window per folder.</summary>
    /// <param name="paths">Full paths of existing files or folders.</param>
    /// <returns><see langword="true"/> if every folder was opened.</returns>
    bool ShowInFolder(IReadOnlyList<string> paths);
}
