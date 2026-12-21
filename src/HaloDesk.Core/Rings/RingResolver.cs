namespace HaloDesk.Core.Rings;

/// <summary>Default <see cref="IRingResolver"/>.</summary>
public sealed class RingResolver : IRingResolver
{
    /// <inheritdoc />
    public RingDefinition Resolve(RingsDocument document, string processName, IReadOnlyList<string> selectedFiles)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selectedFiles);

        var process = NormalizeProcess(processName);

        if (selectedFiles.Count > 0)
        {
            var extensions = selectedFiles.Select(f => NormalizeExtension(Path.GetExtension(f))).ToList();
            var bySelection = Best(document.Rings.Where(r =>
                r.Match is { HasExtensions: true } match
                && MatchesSelection(match, extensions)
                && (!match.HasProcesses || MatchesProcess(match, process))));
            if (bySelection is not null)
            {
                return bySelection;
            }
        }

        var byProcess = Best(document.Rings.Where(r =>
            r.Match is { HasProcesses: true, HasExtensions: false } match && MatchesProcess(match, process)));
        return byProcess ?? document.Default;
    }

    private static RingDefinition? Best(IEnumerable<RingDefinition> candidates)
    {
        RingDefinition? best = null;
        foreach (var ring in candidates)
        {
            // Strictly greater: on a tie the ring that appears first in the file wins.
            if (best is null || ring.Priority > best.Priority)
            {
                best = ring;
            }
        }

        return best;
    }

    private static bool MatchesSelection(RingMatch match, List<string> selectionExtensions)
    {
        var wanted = new HashSet<string>(match.Extensions!.Select(NormalizeExtension), StringComparer.OrdinalIgnoreCase);
        return match.AllowMixedSelection
            ? selectionExtensions.Any(wanted.Contains)
            : selectionExtensions.All(wanted.Contains);
    }

    private static bool MatchesProcess(RingMatch match, string process) =>
        match.Processes!.Any(p => string.Equals(NormalizeProcess(p), process, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeExtension(string? extension)
    {
        var trimmed = (extension ?? string.Empty).Trim();
        return trimmed.Length == 0 || trimmed[0] == '.' ? trimmed : "." + trimmed;
    }

    private static string NormalizeProcess(string? process)
    {
        var trimmed = (process ?? string.Empty).Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? trimmed[..^4] : trimmed;
    }
}
