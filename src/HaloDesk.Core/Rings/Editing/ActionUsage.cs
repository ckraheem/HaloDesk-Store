namespace HaloDesk.Core.Rings.Editing;

/// <summary>
/// Where each action is used in a ring, for the editor's palette: an action can sit at the top level and inside submenus,
/// several times with different arguments.
/// </summary>
public static class ActionUsage
{
    /// <summary>The location of a top-level slice.</summary>
    public const string TopLevel = "";

    /// <summary>Finds every action slice in <paramref name="slices"/> and its submenus.</summary>
    /// <param name="slices">A ring's top-level slices.</param>
    /// <returns>Action id → one location per use: <see cref="TopLevel"/>, or the submenu path such as <c>Encode</c> or <c>Edit › More</c>.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Find(IEnumerable<SliceDraft> slices)
    {
        ArgumentNullException.ThrowIfNull(slices);
        var found = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        Walk(slices, TopLevel, found);
        return found.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static void Walk(IEnumerable<SliceDraft> slices, string path, Dictionary<string, List<string>> found)
    {
        foreach (var slice in slices)
        {
            if (slice.Kind == SliceKind.Submenu)
            {
                var title = slice.Title.Length > 0 ? slice.Title : "Submenu";
                Walk(slice.Children, path.Length == 0 ? title : path + " › " + title, found);
            }
            else if (slice.Kind == SliceKind.Action && slice.ActionId.Length > 0)
            {
                if (!found.TryGetValue(slice.ActionId, out var list))
                {
                    found[slice.ActionId] = list = [];
                }

                list.Add(path);
            }
        }
    }
}
