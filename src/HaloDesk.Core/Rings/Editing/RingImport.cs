using System.Globalization;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>Merges imported rings into the existing ones without replacing anything.</summary>
public static class RingImport
{
    /// <summary>
    /// Appends <paramref name="imported"/> to <paramref name="existing"/>. A ring whose name is taken (including an imported
    /// <c>default</c> or <c>Clipboard</c>) is renamed "name (imported)", "name (imported 2)", … so no existing ring is overwritten.
    /// </summary>
    /// <param name="existing">Current rings.</param>
    /// <param name="imported">Rings from the import file.</param>
    /// <returns>The merged document and the names the imported rings got.</returns>
    public static (RingsDocument Merged, IReadOnlyList<string> Names) Merge(RingsDocument existing, IReadOnlyList<RingDefinition> imported)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(imported);
        var taken = existing.Rings.Select(r => r.Name).ToList();
        var added = new List<RingDefinition>();
        foreach (var ring in imported)
        {
            var name = taken.Contains(ring.Name, StringComparer.OrdinalIgnoreCase) ? FreeName(ring.Name + " (imported)", taken) : ring.Name;
            taken.Add(name);
            added.Add(ring with { Name = name });
        }

        return (existing with { Rings = [.. existing.Rings, .. added] }, [.. added.Select(r => r.Name)]);
    }

    /// <summary>Picks a name not in <paramref name="taken"/>: the name itself, else with " 2", " 3", … (inside the parentheses for "(imported)").</summary>
    /// <param name="name">Wanted name.</param>
    /// <param name="taken">Names in use (case-insensitive).</param>
    /// <returns>A free name.</returns>
    public static string FreeName(string name, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(name))
        {
            return name;
        }

        for (var n = 2; ; n++)
        {
            var candidate = name.EndsWith(')')
                ? string.Create(CultureInfo.InvariantCulture, $"{name[..^1]} {n})")
                : string.Create(CultureInfo.InvariantCulture, $"{name} {n}");
            if (!used.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
