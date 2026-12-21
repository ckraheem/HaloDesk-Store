using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Projects;

/// <summary>How the project folder of a window was found.</summary>
public enum ProjectFolderSource
{
    /// <summary>The solution open in that Visual Studio.</summary>
    VisualStudio,

    /// <summary>The window title (a path in it, or a folder or solution name found under the project roots).</summary>
    WindowTitle,

    /// <summary>The fixed <c>projectFolder</c> setting.</summary>
    Setting,
}

/// <summary>The project folder the Dev ring's <c>{project}</c> stands for.</summary>
/// <param name="Path">Full folder path.</param>
/// <param name="Source">How it was found.</param>
public sealed record ProjectFolder(string Path, ProjectFolderSource Source)
{
    /// <summary>Gets the folder's name, e.g. <c>HaloDesk</c>.</summary>
    public string Name => System.IO.Path.GetFileName(Path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : Path;
}

/// <summary>
/// Works out which project the window the ring was opened over has open, so the Dev ring builds the solution of that Visual
/// Studio or VS Code window rather than one fixed folder.
/// </summary>
public interface IProjectFolderResolver
{
    /// <summary>Finds the project folder for a window. Results are kept for a few seconds per window.</summary>
    /// <param name="context">Captured context (window, process, title).</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The folder, or <see langword="null"/> if neither the window nor the <c>projectFolder</c> setting gives one.</returns>
    Task<ProjectFolder?> ResolveAsync(ActionContext context, CancellationToken ct);

    /// <summary>Starts <see cref="ResolveAsync"/> in the background, so the answer is ready when a slice is picked.</summary>
    /// <param name="context">Captured context.</param>
    void Prefetch(ActionContext context);

    /// <summary>Gets an answer already found for this window, without waiting.</summary>
    /// <param name="context">Captured context.</param>
    /// <param name="folder">The folder (<see langword="null"/> when none was found).</param>
    /// <returns><see langword="true"/> if the lookup for this window has finished.</returns>
    bool TryPeek(ActionContext context, out ProjectFolder? folder);
}
