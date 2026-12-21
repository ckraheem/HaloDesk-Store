using System.Text.RegularExpressions;

namespace HaloDesk.Core.Projects;

/// <summary>What a window title says about the project open in it.</summary>
/// <param name="Paths">Full paths found in the title (VS Code with <c>${rootPath}</c>, Rider's <c>[path]</c>, a terminal).</param>
/// <param name="Names">Project or folder names, most likely first (Visual Studio's solution, VS Code's folder).</param>
internal sealed record ProjectTitleHint(IReadOnlyList<string> Paths, IReadOnlyList<string> Names)
{
    /// <summary>Gets the hint for a title that says nothing.</summary>
    public static ProjectTitleHint None { get; } = new([], []);

    /// <summary>Gets a value indicating whether the title said nothing usable.</summary>
    public bool IsEmpty => Paths.Count == 0 && Names.Count == 0;
}

/// <summary>Reads the project from IDE window titles. Pure string work; the folders are looked up elsewhere.</summary>
internal static partial class ProjectTitleParser
{
    // " - " (Visual Studio, VS Code), " – " (Rider), " — " (VS Code on some setups).
    private static readonly string[] Separators = [" - ", " – ", " — "];

    /// <summary>Reads a window title.</summary>
    /// <param name="processName">Process name without <c>.exe</c>, e.g. <c>devenv</c>, <c>Code</c>, <c>rider64</c>.</param>
    /// <param name="title">The window title.</param>
    /// <returns>The paths and names it mentions.</returns>
    public static ProjectTitleHint Parse(string processName, string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return ProjectTitleHint.None;
        }

        var text = title.Trim();
        var paths = new List<string>();
        foreach (Match match in BracketedPath().Matches(text))
        {
            paths.Add(match.Groups[1].Value.Trim());
        }

        text = BracketedPath().Replace(text, string.Empty);
        var parts = text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.TrimStart('●', '*', ' ')) // VS Code's "unsaved" dot
            .Where(p => p.Length > 0)
            .ToList();
        paths.AddRange(parts.Select(StripAdministrator).Where(IsFullPath));

        var names = Kind(processName) switch
        {
            IdeKind.VisualStudio => VisualStudioNames(parts),
            IdeKind.Code => CodeNames(parts),
            IdeKind.Rider => parts.Count > 0 ? [StripStatus(parts[0])] : [],
            _ => [],
        };

        return new ProjectTitleHint(
            [.. paths.Distinct(StringComparer.OrdinalIgnoreCase)],
            [.. names.Where(n => n.Length > 0 && !IsFullPath(n) && IsPlainName(n)).Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    /// <summary>Whether HaloDesk can read the project of this process's windows from their titles.</summary>
    /// <param name="processName">Process name without <c>.exe</c>.</param>
    /// <returns><see langword="true"/> for Visual Studio, VS Code and Rider.</returns>
    public static bool IsIde(string processName) => Kind(processName) != IdeKind.Other;

    // "HaloDesk - Microsoft Visual Studio", "HaloDesk (Running) - Microsoft Visual Studio (Administrator)".
    private static List<string> VisualStudioNames(List<string> parts) =>
        parts.Count >= 2 && parts[^1].Contains("Visual Studio", StringComparison.OrdinalIgnoreCase) ? [StripStatus(parts[0])] : [];

    // Default: "file.cs - HaloDesk - Visual Studio Code"; with a profile "file.cs - HaloDesk - Work - Visual Studio Code";
    // no editor open: "HaloDesk - Visual Studio Code". The folder follows the file name (then a profile name, if any).
    private static List<string> CodeNames(List<string> parts)
    {
        var app = parts.FindLastIndex(p => p.StartsWith("Visual Studio Code", StringComparison.OrdinalIgnoreCase) || p.Equals("Insiders", StringComparison.OrdinalIgnoreCase));
        if (app > 0 && parts[app].Equals("Insiders", StringComparison.OrdinalIgnoreCase))
        {
            app--; // "Visual Studio Code - Insiders" was split in two.
        }

        var body = app >= 0 ? parts.Take(app).ToList() : parts;
        if (body.Count == 0)
        {
            return [];
        }

        // The first part is the open file when there is more than one; it is the folder only when it is alone.
        return [.. body.Count == 1 ? body : body.Skip(1)];
    }

    private static string StripStatus(string name) => TrailingParenthesis().Replace(name, string.Empty).Trim();

    private static string StripAdministrator(string part) => part.StartsWith("Administrator:", StringComparison.OrdinalIgnoreCase)
        ? part["Administrator:".Length..].Trim()
        : part;

    private static bool IsFullPath(string text) =>
        text.Length >= 3 && text.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathFullyQualified(text);

    // A folder or solution name: no path separators or wildcards.
    private static bool IsPlainName(string text) => text.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) < 0;

    private static IdeKind Kind(string processName) => processName.ToLowerInvariant() switch
    {
        "devenv" => IdeKind.VisualStudio,
        "code" or "code - insiders" or "cursor" or "codium" or "vscodium" => IdeKind.Code,
        "rider64" or "rider" => IdeKind.Rider,
        _ => IdeKind.Other,
    };

    [GeneratedRegex(@"\[([A-Za-z]:\\[^\]]*|\\\\[^\]]+)\]")]
    private static partial Regex BracketedPath();

    [GeneratedRegex(@"\s*\([^()]*\)\s*$")]
    private static partial Regex TrailingParenthesis();

    private enum IdeKind
    {
        Other,
        VisualStudio,
        Code,
        Rider,
    }
}
