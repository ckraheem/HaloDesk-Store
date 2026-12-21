using System.Globalization;

namespace HaloDesk.Core.Rings;

/// <summary>Texts for the ring's center: what the ring acts on, shown before a slice is aimed at.</summary>
public static class RingLabels
{
    /// <summary>
    /// Summarizes a selection: <c>photo.jpg</c> for one file, <c>3 JPG</c> when all share an extension, <c>3 files</c> or
    /// <c>2 folders</c> otherwise, <c>4 items</c> for files and folders together.
    /// </summary>
    /// <param name="paths">Selected paths.</param>
    /// <param name="isFolder">Tells folders apart (a path with no extension is not enough: folders can have dots).</param>
    /// <returns>The summary, or <see langword="null"/> for an empty selection.</returns>
    public static string? SelectionSummary(IReadOnlyList<string> paths, Func<string, bool> isFolder)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(isFolder);
        if (paths.Count == 0)
        {
            return null;
        }

        if (paths.Count == 1)
        {
            return Path.GetFileName(Path.TrimEndingDirectorySeparator(paths[0]));
        }

        var folders = paths.Count(isFolder);
        var count = paths.Count.ToString(CultureInfo.InvariantCulture);
        if (folders == paths.Count)
        {
            return $"{count} folders";
        }

        if (folders > 0)
        {
            return $"{count} items";
        }

        var extensions = paths.Select(p => Path.GetExtension(p).TrimStart('.').ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToList();
        return extensions is [{ Length: > 0 } only] ? $"{count} {only}" : $"{count} files";
    }

    /// <summary>
    /// The center's title before anything is aimed at: the selection summary, else the ring's name (unless it is the
    /// default ring), else the app in front.
    /// </summary>
    /// <param name="selection">Selection summary, if any.</param>
    /// <param name="ringName">The ring shown.</param>
    /// <param name="processName">Foreground process name.</param>
    /// <returns>The title; empty when there is nothing useful to say.</returns>
    public static string ContextTitle(string? selection, string ringName, string processName)
    {
        if (!string.IsNullOrEmpty(selection))
        {
            return selection;
        }

        if (!string.Equals(ringName, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase))
        {
            return ringName;
        }

        return string.IsNullOrEmpty(processName) ? "HaloDesk" : char.ToUpperInvariant(processName[0]) + processName[1..];
    }
}
