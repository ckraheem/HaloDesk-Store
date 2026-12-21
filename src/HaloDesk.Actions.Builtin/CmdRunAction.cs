using HaloDesk.Actions.Builtin.Commands;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Projects;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>cmd.run</c>: runs a program with an argument list. Args: <c>path</c>, <c>arg1</c>…<c>argN</c>, <c>workingDirectory</c>,
/// <c>mode</c> (<c>window</c>: its own window, HaloDesk does not wait; <c>background</c>: no window, a toast reports the exit code
/// and last output line), <c>timeout</c> (seconds, background only) and <c>confirm</c> (<c>"false"</c> skips the confirm bubble;
/// confirmation is on by default). Nothing is passed through a shell.
/// </summary>
public sealed class CmdRunAction : IConfirmableAction
{
    private readonly IProcessLauncher _launcher;
    private readonly IToastService _toast;
    private readonly IConfigStore _config;
    private readonly IProjectFolderResolver? _projects;

    /// <summary>Initializes a new instance of the <see cref="CmdRunAction"/> class.</summary>
    /// <param name="launcher">Process launcher.</param>
    /// <param name="toast">Toasts.</param>
    /// <param name="config">Settings (the fallback project folder for <c>{project}</c>).</param>
    /// <param name="projects">
    /// Finds the project of the window the ring was opened over for <c>{project}</c>; <see langword="null"/> always uses the
    /// <c>projectFolder</c> setting.
    /// </param>
    public CmdRunAction(IProcessLauncher launcher, IToastService toast, IConfigStore config, IProjectFolderResolver? projects = null)
    {
        _launcher = launcher;
        _toast = toast;
        _config = config;
        _projects = projects;
    }

    /// <inheritdoc />
    public string Id => "cmd.run";

    /// <inheritdoc />
    public string Title => "Run command";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => true;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context)
    {
        // Called as the ring opens: start looking up this window's project so it is known when a slice is picked.
        _projects?.Prefetch(context);
        return true;
    }

    /// <inheritdoc />
    public bool NeedsConfirmation(IReadOnlyDictionary<string, string> args) =>
        !string.Equals(ActionArgs.Get(args, "confirm"), "false", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public ConfirmationPrompt Describe(ActionContext context, IReadOnlyDictionary<string, string> args)
    {
        // The lookup started when the ring opened; it has almost always finished by the time a slice is clicked.
        var project = _config.Settings.ProjectFolder;
        if (_projects is not null && CommandSpec.UsesProject(args))
        {
            project = _projects.TryPeek(context, out var found) ? found?.Path : null;
            if (project is null)
            {
                return new ConfirmationPrompt($"Run \"{Title}\"?", "in the project open in this window");
            }
        }

        return CommandSpec.TryParse(args, project, out var spec, out _)
            ? new ConfirmationPrompt($"Run \"{spec.Label}\"?", spec.Preview)
            : new ConfirmationPrompt($"Run \"{Title}\"?");
    }

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            ProjectFolder? project = null;
            if (CommandSpec.UsesProject(args))
            {
                project = _projects is null
                    ? (string.IsNullOrWhiteSpace(_config.Settings.ProjectFolder) ? null : new ProjectFolder(_config.Settings.ProjectFolder, ProjectFolderSource.Setting))
                    : await _projects.ResolveAsync(context, ct).ConfigureAwait(false);
            }

            if (!CommandSpec.TryParse(args, project?.Path, out var spec, out var error) || (error = spec.CheckWorkingDirectory()) is not null)
            {
                return ActionResult.Fail(error!);
            }

            // "dotnet build in HaloDesk": with several solutions open, the toast says which one ran.
            var label = project is null ? spec.Label : $"{spec.Label} in {project.Name}";
            if (spec.Background)
            {
                return await CommandRunner.RunAsync(_launcher, _toast, label, spec.ToRunRequest(), ct).ConfigureAwait(false);
            }

            _launcher.Start(new ProcessLaunchRequest(spec.FileName, spec.Arguments, spec.WorkingDirectory, UseShellExecute: false));
            return project is null ? ActionResult.Ok : new ActionResult(true, $"Started {label}");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Could not run the command: {ex.Message}");
        }
    }
}
