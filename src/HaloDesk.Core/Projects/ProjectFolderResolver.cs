using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Core.Projects;

/// <summary>
/// Finds the project of the window the ring was opened over, in this order: the solution open in that Visual Studio
/// (asked directly), a full path in the window title, a folder or solution name from the title (Visual Studio, VS Code,
/// Rider) looked up under the project roots, and finally the fixed <c>projectFolder</c> setting.
/// </summary>
public sealed partial class ProjectFolderResolver : IProjectFolderResolver
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(20);
    private static readonly string[] ProjectFileExtensions = [".sln", ".slnx", ".csproj", ".vbproj", ".fsproj", ".code-workspace"];

    private readonly IConfigStore _config;
    private readonly IVisualStudioProbe? _visualStudio;
    private readonly ILogger<ProjectFolderResolver> _logger;
    private readonly Lock _gate = new();
    private Entry? _last;

    /// <summary>Initializes a new instance of the <see cref="ProjectFolderResolver"/> class.</summary>
    /// <param name="config">Settings (<c>projectFolder</c>, <c>projectRoots</c>).</param>
    /// <param name="logger">Logger (folders at Debug only; window titles are never logged).</param>
    /// <param name="visualStudio">Asks Visual Studio for its solution; <see langword="null"/> reads titles only.</param>
    public ProjectFolderResolver(IConfigStore config, ILogger<ProjectFolderResolver> logger, IVisualStudioProbe? visualStudio = null)
    {
        _config = config;
        _logger = logger;
        _visualStudio = visualStudio;
        _config.SettingsChanged += (_, _) => Forget();
    }

    /// <inheritdoc />
    public Task<ProjectFolder?> ResolveAsync(ActionContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        Entry entry;
        lock (_gate)
        {
            if (_last is not { } last || !last.IsFor(context) || last.Age > CacheLifetime)
            {
                last = new Entry(context.ForegroundHwnd, context.ForegroundWindowTitle, Environment.TickCount64);
                // Off the caller's (UI) thread: the Visual Studio call and the title search can take a moment.
                var started = last;
                last.Task = Task.Run(() => ResolveSafeAsync(context, started));
                _last = last;
            }

            entry = last;
        }

        return entry.Task!.WaitAsync(ct);
    }

    /// <inheritdoc />
    public void Prefetch(ActionContext context) => _ = ResolveAsync(context, CancellationToken.None);

    /// <inheritdoc />
    public bool TryPeek(ActionContext context, out ProjectFolder? folder)
    {
        ArgumentNullException.ThrowIfNull(context);
        lock (_gate)
        {
            if (_last is { Done: true } last && last.IsFor(context) && last.Age <= CacheLifetime)
            {
                folder = last.Value;
                return true;
            }
        }

        folder = null;
        return false;
    }

    /// <summary>The folders searched for a project name: <c>projectRoots</c>, the folder above <c>projectFolder</c>, and
    /// <c>%USERPROFILE%\source\repos</c> and <c>%USERPROFILE%\source</c>.</summary>
    /// <param name="settings">Settings.</param>
    /// <returns>Full paths, without duplicates.</returns>
    internal static IReadOnlyList<string> Roots(AppSettings settings)
    {
        var roots = new List<string>();
        roots.AddRange(settings.ProjectRoots.Select(Expand));
        if (!string.IsNullOrWhiteSpace(settings.ProjectFolder) && Path.GetDirectoryName(Expand(settings.ProjectFolder).TrimEnd('\\')) is { } parent)
        {
            roots.Add(parent);
        }

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 0)
        {
            roots.Add(Path.Combine(profile, "source", "repos"));
            roots.Add(Path.Combine(profile, "source"));
        }

        return [.. roots.Where(r => r.Length > 0 && Path.IsPathFullyQualified(r)).Select(r => r.TrimEnd('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The folder a path from Visual Studio or a title stands for: the folder itself, or the folder of a solution or project file.</summary>
    /// <param name="path">A path.</param>
    /// <returns>The folder, or <see langword="null"/> if it does not exist or is some other file.</returns>
    internal static string? FolderOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var full = Expand(path.Trim().Trim('"'));
        if (!Path.IsPathFullyQualified(full))
        {
            return null;
        }

        if (Directory.Exists(full))
        {
            return full.TrimEnd('\\', '/') is { Length: > 2 } trimmed ? trimmed : full;
        }

        return File.Exists(full) && ProjectFileExtensions.Contains(Path.GetExtension(full), StringComparer.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(full)
            : null;
    }

    private static string Expand(string value) => Environment.ExpandEnvironmentVariables(value.Trim());

    private async Task<ProjectFolder?> ResolveSafeAsync(ActionContext context, Entry entry)
    {
        ProjectFolder? folder = null;
        try
        {
            folder = await ResolveCoreAsync(context).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Not finding the project means "use the setting"; it must never fail the action.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailed(_logger, ex);
            folder = Fallback(_config.Settings);
        }

        lock (_gate)
        {
            entry.Value = folder;
            entry.Done = true;
        }

        if (folder is not null)
        {
            LogFound(_logger, folder.Source, folder.Path);
        }

        return folder;
    }

    private async Task<ProjectFolder?> ResolveCoreAsync(ActionContext context)
    {
        var settings = _config.Settings;
        if (FolderOf(await AskVisualStudioAsync(context).ConfigureAwait(false)) is { } solution)
        {
            return new ProjectFolder(solution, ProjectFolderSource.VisualStudio);
        }

        var hint = ProjectTitleParser.Parse(context.ForegroundProcessName, context.ForegroundWindowTitle);
        if (hint.Paths.Select(FolderOf).FirstOrDefault(f => f is not null) is { } titled)
        {
            return new ProjectFolder(titled, ProjectFolderSource.WindowTitle);
        }

        if (hint.Names.Count > 0)
        {
            var roots = Roots(settings);
            foreach (var name in hint.Names)
            {
                if (ProjectFolderSearch.Find(name, roots) is { } found)
                {
                    return new ProjectFolder(found, ProjectFolderSource.WindowTitle);
                }
            }
        }

        return Fallback(settings);
    }

    private async Task<string?> AskVisualStudioAsync(ActionContext context)
    {
        if (_visualStudio is null || context.ForegroundHwnd == 0
            || !context.ForegroundProcessName.Equals("devenv", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return await _visualStudio.GetSolutionPathAsync(context.ForegroundHwnd, ProbeTimeout).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A Visual Studio that cannot answer leaves the window title to go by.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailed(_logger, ex);
            return null;
        }
    }

    private static ProjectFolder? Fallback(AppSettings settings) => string.IsNullOrWhiteSpace(settings.ProjectFolder)
        ? null
        : new ProjectFolder(Expand(settings.ProjectFolder), ProjectFolderSource.Setting);

    private void Forget()
    {
        lock (_gate)
        {
            _last = null;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Project folder from {Source}: {Folder}")]
    private static partial void LogFound(ILogger logger, ProjectFolderSource source, string folder);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not work out the project of the window")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    private sealed class Entry(nint hwnd, string title, long startedAt)
    {
        public Task<ProjectFolder?>? Task { get; set; }

        public ProjectFolder? Value { get; set; }

        public bool Done { get; set; }

        public TimeSpan Age => TimeSpan.FromMilliseconds(Environment.TickCount64 - startedAt);

        public bool IsFor(ActionContext context) =>
            context.ForegroundHwnd == hwnd && string.Equals(context.ForegroundWindowTitle, title, StringComparison.Ordinal);
    }
}
