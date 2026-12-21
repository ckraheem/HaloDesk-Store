using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Processes;

namespace HaloDesk.Actions.Builtin.Commands;

/// <summary>
/// A command read from a ring item: <c>path</c>, <c>arg1</c>…<c>argN</c>, <c>workingDirectory</c>, <c>mode</c> and
/// <c>timeout</c>. Environment variables such as <c>%USERPROFILE%</c> are expanded in every value. Arguments stay a list.
/// </summary>
/// <param name="FileName">Program.</param>
/// <param name="Arguments">Arguments.</param>
/// <param name="WorkingDirectory">Working directory, if set.</param>
/// <param name="Background">Run without a window and report the result in a toast (<c>"mode": "background"</c>).</param>
/// <param name="Timeout">Longest a background run may take.</param>
internal sealed record CommandSpec(string FileName, IReadOnlyList<string> Arguments, string? WorkingDirectory, bool Background, TimeSpan Timeout)
{
    /// <summary>Default for <c>timeout</c>.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Placeholder for the project folder set in Settings.</summary>
    public const string ProjectToken = "{project}";

    /// <summary>Gets a short label such as <c>git pull</c> or <c>appcmd recycle</c>.</summary>
    public string Label
    {
        get
        {
            var name = Path.GetFileNameWithoutExtension(FileName);
            var first = Arguments.Count > 0 ? Arguments[0] : null;
            return first is { Length: > 0 and <= 20 } && first[0] is not ('-' or '/') && first.IndexOfAny(['\\', ':', ' ']) < 0
                ? $"{name} {first}"
                : name;
        }
    }

    /// <summary>Gets the confirm bubble's detail: the command line and, if set, the folder it runs in.</summary>
    public string Preview => WorkingDirectory is null
        ? CommandLinePreview.Format(FileName, Arguments)
        : $"{CommandLinePreview.Format(FileName, Arguments)}\nin {WorkingDirectory}";

    /// <summary>Reads a command from ring item arguments.</summary>
    /// <param name="args">Arguments.</param>
    /// <param name="projectFolder">Replaces <c>{project}</c> in every value (Settings → Integrations → Project folder).</param>
    /// <param name="spec">The command.</param>
    /// <param name="error">Why the arguments are invalid.</param>
    /// <returns><see langword="true"/> if valid.</returns>
    public static bool TryParse(IReadOnlyDictionary<string, string> args, string? projectFolder, out CommandSpec spec, out string? error)
    {
        spec = null!;
        var path = ActionArgs.Get(args, "path");
        if (path is null)
        {
            error = "No \"path\" (program) is configured for this slice.";
            return false;
        }

        if (!TryParseMode(args, out var background, out error) || !TryParseTimeout(args, out var timeout, out error))
        {
            return false;
        }

        if (UsesProject(args) && string.IsNullOrWhiteSpace(projectFolder))
        {
            error = "Could not tell which project this window has open. Open the solution in Visual Studio, add your repositories " +
                "folder under Settings → Integrations → Project roots, or set a fallback Project folder there.";
            return false;
        }

        string Resolve(string value) => Expand(value.Replace(ProjectToken, projectFolder ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        var workingDirectory = ActionArgs.Get(args, "workingDirectory") is { } wd ? Resolve(wd) : null;
        spec = new CommandSpec(Resolve(path), [.. ActionArgs.GetPositional(args).Select(Resolve)], workingDirectory, background, timeout);
        return true;
    }

    /// <summary>Whether any argument uses <c>{project}</c>.</summary>
    /// <param name="args">Ring item arguments.</param>
    /// <returns><see langword="true"/> if the command runs in the project folder.</returns>
    public static bool UsesProject(IReadOnlyDictionary<string, string> args) =>
        args.Values.Any(v => v.Contains(ProjectToken, StringComparison.OrdinalIgnoreCase));

    /// <summary>Checks that the working directory exists.</summary>
    /// <returns>An error message, or <see langword="null"/>.</returns>
    public string? CheckWorkingDirectory() => WorkingDirectory is not null && !Directory.Exists(WorkingDirectory)
        ? $"The folder {WorkingDirectory} does not exist. Check \"workingDirectory\" in rings.json."
        : null;

    /// <summary>Gets the request for a background run.</summary>
    /// <param name="runAsAdministrator">Whether to elevate.</param>
    /// <returns>The request.</returns>
    public ProcessRunRequest ToRunRequest(bool runAsAdministrator = false) =>
        new(FileName, Arguments, WorkingDirectory, Timeout, CaptureOutput: !runAsAdministrator, runAsAdministrator);

    private static string Expand(string value) => Environment.ExpandEnvironmentVariables(value);

    private static bool TryParseMode(IReadOnlyDictionary<string, string> args, out bool background, out string? error)
    {
        var mode = ActionArgs.Get(args, "mode") ?? "window";
        background = mode.Equals("background", StringComparison.OrdinalIgnoreCase);
        error = background || mode.Equals("window", StringComparison.OrdinalIgnoreCase)
            ? null
            : $"Unknown mode \"{mode}\". Use \"window\" or \"background\".";
        return error is null;
    }

    private static bool TryParseTimeout(IReadOnlyDictionary<string, string> args, out TimeSpan timeout, out string? error)
    {
        timeout = DefaultTimeout;
        error = null;
        if (ActionArgs.Get(args, "timeout") is not { } text)
        {
            return true;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= 3600)
        {
            timeout = TimeSpan.FromSeconds(seconds);
            return true;
        }

        error = "\"timeout\" must be a number of seconds from 1 to 3600.";
        return false;
    }
}
