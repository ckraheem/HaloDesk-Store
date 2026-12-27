namespace HaloDesk.Core.Rings.Editing;

/// <summary>How a ring ranks when several fit.</summary>
/// <param name="Value">Priority in <c>rings.json</c>.</param>
/// <param name="Label">What it means.</param>
public sealed record RingPriority(int Value, string Label)
{
    /// <inheritdoc />
    public override string ToString() => Label;
}

/// <summary>Everyday names for what <c>rings.json</c> calls process names, built-in rings and errors.</summary>
public static class RingWords
{
    private static readonly Dictionary<string, string> Apps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Google Chrome", ["msedge"] = "Microsoft Edge", ["firefox"] = "Firefox", ["brave"] = "Brave", ["opera"] = "Opera", ["vivaldi"] = "Vivaldi",
        ["winword"] = "Word", ["excel"] = "Excel", ["powerpnt"] = "PowerPoint", ["outlook"] = "Outlook", ["olk"] = "Outlook (new)", ["onenote"] = "OneNote",
        ["ms-teams"] = "Teams", ["slack"] = "Slack", ["explorer"] = "File Explorer", ["notepad"] = "Notepad", ["mspaint"] = "Paint", ["acrobat"] = "Adobe Acrobat",
        ["devenv"] = "Visual Studio", ["code"] = "VS Code", ["rider64"] = "Rider", ["ssms"] = "SQL Server Management Studio", ["azuredatastudio"] = "Azure Data Studio",
        ["windowsterminal"] = "Windows Terminal", ["pwsh"] = "PowerShell 7", ["powershell"] = "PowerShell", ["cmd"] = "Command Prompt",
    };

    /// <summary>Gets groups of file types people think of as one kind.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<string> Extensions)> FileKinds { get; } =
    [
        ("Pictures", [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic", ".heif", ".avif", ".svg"]),
        ("Word documents", [".docx", ".doc", ".rtf", ".odt"]),
        ("Excel files", [".xlsx", ".xls", ".xlsm", ".csv"]),
        ("PowerPoint files", [".pptx", ".ppt"]),
        ("PDF files", [".pdf"]),
        ("Videos", [".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv"]),
        ("Music and sound", [".mp3", ".wav", ".m4a", ".flac", ".ogg", ".wma"]),
        ("Text files", [".txt", ".md", ".log"]),
        ("ZIP files", [".zip", ".7z", ".rar"]),
    ];

    /// <summary>Gets what to offer for "open when these files are selected": whole kinds first, then single endings.</summary>
    public static IReadOnlyList<(string Label, IReadOnlyList<string> Extensions)> FileChoices { get; } =
    [
        .. FileKinds.Select(k => (k.Name, k.Extensions)),
        .. FileKinds.SelectMany(k => k.Extensions.Select(e => ($"Only {e} ({k.Name})", (IReadOnlyList<string>)[e]))),
    ];

    /// <summary>Gets the ways to order rings that fit at the same time.</summary>
    /// <param name="current">The ring's present priority, always part of the list.</param>
    /// <returns>Priorities with their meaning.</returns>
    public static IReadOnlyList<RingPriority> Priorities(int current)
    {
        List<RingPriority> list = [new(20, "This one, always"), new(10, "This one, before most others"), new(0, "No preference"), new(-10, "The other one")];
        if (!list.Any(p => p.Value == current))
        {
            list.Add(new(current, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Its own order: {current}")));
        }

        return list;
    }

    /// <summary>Gets the name people know an app by.</summary>
    /// <param name="process">Process name without .exe.</param>
    /// <returns>The app's name, or the process name.</returns>
    public static string App(string process) => Apps.TryGetValue(process ?? string.Empty, out var name) ? name : process ?? string.Empty;

    /// <summary>Gets the name the editor shows for a ring.</summary>
    /// <param name="name">Name in <c>rings.json</c>.</param>
    /// <returns>The shown name.</returns>
    public static string Ring(string name) =>
        string.Equals(name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase) ? "Main ring"
        : string.Equals(name, RingDefinition.ClipboardName, StringComparison.OrdinalIgnoreCase) ? "Clipboard ring"
        : name;

    /// <summary>Says when a ring opens.</summary>
    /// <param name="ring">The ring.</param>
    /// <returns>A short text for the list of rings.</returns>
    public static string Opens(RingDraft ring)
    {
        ArgumentNullException.ThrowIfNull(ring);
        if (ring.IsBuiltIn)
        {
            return string.Equals(ring.Name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase) ? "Opens everywhere else" : "Opens with its own hotkey";
        }

        List<string> parts = [.. ring.Processes.Select(App), .. ring.Extensions];
        return parts.Count switch
        {
            0 => "Not set up yet",
            <= 3 => string.Join(", ", parts),
            _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{parts[0]}, {parts[1]} and {parts.Count - 2} more"),
        };
    }

    /// <summary>Finds what must be fixed before the rings can be saved, in words that name the ring as the editor does.</summary>
    /// <param name="draft">The rings.</param>
    /// <returns>The problems; empty when they can be saved.</returns>
    public static IReadOnlyList<string> Problems(RingsDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var problems = new List<string>();
        foreach (var ring in draft.Rings)
        {
            var name = Ring(ring.Name);
            if (string.IsNullOrWhiteSpace(ring.Name))
            {
                problems.Add("One ring has no name.");
            }
            else if (draft.Rings.Count(r => string.Equals(r.Name, ring.Name, StringComparison.OrdinalIgnoreCase)) > 1)
            {
                problems.Add($"Two rings are called \"{name}\". Rename one of them.");
            }

            if (!ring.IsBuiltIn && ring.Processes.Count == 0 && ring.Extensions.Count == 0)
            {
                problems.Add($"{name}: choose an app or a file type, so HaloDesk knows when to open it.");
            }

            Slices(ring.Slices, name, problems);
        }

        return [.. problems.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Finds slices that are saved but would do nothing yet.</summary>
    /// <param name="draft">The rings.</param>
    /// <returns>One line per slice.</returns>
    public static IReadOnlyList<string> Unfinished(RingsDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return [.. draft.Rings.SelectMany(r => Walk(r.Slices).Where(s => s.Problem is not null).Select(s => $"{Ring(r.Name)}{(s.Title.Length > 0 ? $", \"{s.Title}\"" : string.Empty)}: {s.Problem}"))];
    }

    private static IEnumerable<SliceDraft> Walk(IEnumerable<SliceDraft> slices) => slices.SelectMany(s => Walk(s.Children).Prepend(s));

    private static void Slices(IReadOnlyCollection<SliceDraft> slices, string where, List<string> problems)
    {
        if (RingDraft.SlicesError(slices) is { } error)
        {
            problems.Add($"{where}: {error}");
        }

        foreach (var submenu in slices.Where(s => s.Kind == SliceKind.Submenu))
        {
            Slices(submenu.Children, $"{where} › {(submenu.Title.Length > 0 ? submenu.Title : "Submenu")}", problems);
        }
    }
}
