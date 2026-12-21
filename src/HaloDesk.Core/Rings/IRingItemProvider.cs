using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Rings;

/// <summary>Generates slices when a ring opens, for example the most recent clipboard items.</summary>
public interface IRingItemProvider
{
    /// <summary>Gets the id used in <c>rings.json</c> (<c>"provider": "\u..."</c>).</summary>
    string Id { get; }

    /// <summary>Returns exactly <paramref name="count"/> slices or fewer. Must be fast and must not throw.</summary>
    /// <param name="context">The context captured before the ring opened.</param>
    /// <param name="count">Number of slots the provider fills.</param>
    /// <returns>Generated slices; each one runs an action.</returns>
    IReadOnlyList<RingItem> GetItems(ActionContext context, int count);
}

/// <summary>A provider whose slices can be pinned (Shift+number or right-click on the slice).</summary>
public interface IPinnableRingItemProvider : IRingItemProvider
{
    /// <summary>Pins or unpins the entry behind a generated slice.</summary>
    /// <param name="item">A slice this provider generated.</param>
    /// <returns><see langword="true"/> if the entry is now pinned, <see langword="false"/> if unpinned, <see langword="null"/> if unknown.</returns>
    bool? TogglePin(RingItem item);
}
