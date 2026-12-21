using HaloDesk.Core.Actions;
using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Search;

/// <summary>
/// Type-to-search over every configured slice in every ring (they carry their arguments) plus registered actions that no ring
/// uses yet. Results are ranked: title starts with the query, then a word in the title does, then the title or id contains it.
/// </summary>
public static class ActionSearch
{
    /// <summary>Finds slices matching <paramref name="query"/>.</summary>
    /// <param name="query">Text the user typed.</param>
    /// <param name="rings">All rings.</param>
    /// <param name="registry">Registered actions.</param>
    /// <param name="max">Maximum number of results.</param>
    /// <returns>Matching items, best first. Each has a concrete title.</returns>
    public static IReadOnlyList<RingItem> Search(string query, RingsDocument rings, IActionRegistry registry, int max = RingDefinition.MaxItems)
    {
        ArgumentNullException.ThrowIfNull(rings);
        ArgumentNullException.ThrowIfNull(registry);
        query = query?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return [];
        }

        var candidates = new List<(RingItem Item, int Score, int Order)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in rings.Rings.SelectMany(r => Leaves(r.Items)))
        {
            usedActions.Add(item.ActionId!);
            var title = item.Title ?? (registry.TryGet(item.ActionId!, out var action) ? action.Title : item.ActionId!);
            if (!seen.Add(Key(title, item)))
            {
                continue;
            }

            var score = Score(query, title, item.ActionId!);
            if (score > 0)
            {
                candidates.Add((item with { Title = title }, score, candidates.Count));
            }
        }

        foreach (var action in registry.All.Where(a => !usedActions.Contains(a.Id)))
        {
            var score = Score(query, action.Title, action.Id);
            if (score > 0)
            {
                candidates.Add((new RingItem(action.Title, null, action.Id), score, candidates.Count));
            }
        }

        return candidates
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Order)
            .Take(max)
            .Select(c => c.Item)
            .ToList();
    }

    private static IEnumerable<RingItem> Leaves(IReadOnlyList<RingItem>? items)
    {
        foreach (var item in items ?? [])
        {
            if (item.IsSubmenu)
            {
                foreach (var child in Leaves(item.Items))
                {
                    yield return child;
                }
            }
            else if (!string.IsNullOrWhiteSpace(item.ActionId))
            {
                yield return item;
            }
        }
    }

    private static int Score(string query, string title, string actionId)
    {
        if (title.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        if (title.Split(' ', '-', '_', '.').Any(word => word.StartsWith(query, StringComparison.OrdinalIgnoreCase)))
        {
            return 2;
        }

        // Ids only match at a segment start ("paste" → snippet.paste); a loose substring ("th" in launch.path) is noise.
        return title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || actionId.StartsWith(query, StringComparison.OrdinalIgnoreCase)
            || actionId.Split('.').Any(segment => segment.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            ? 1
            : 0;
    }

    private static string Key(string title, RingItem item)
    {
        var args = item.Args is null ? string.Empty : string.Join('\u001f', item.Args.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => a.Key + "=" + a.Value));
        return title + '\u001e' + item.ActionId + '\u001e' + args;
    }
}
