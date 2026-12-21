using System.Diagnostics.CodeAnalysis;

namespace HaloDesk.Core.Actions;

/// <summary>Looks up registered actions by <see cref="IRadialAction.Id"/>.</summary>
public interface IActionRegistry
{
    /// <summary>Gets every registered action.</summary>
    IReadOnlyCollection<IRadialAction> All { get; }

    /// <summary>Finds an action by id (case-insensitive).</summary>
    /// <param name="id">Action id.</param>
    /// <param name="action">The action, if found.</param>
    /// <returns><see langword="true"/> if found.</returns>
    bool TryGet(string id, [NotNullWhen(true)] out IRadialAction? action);
}
