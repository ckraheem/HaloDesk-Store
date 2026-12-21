using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Core.Actions;

/// <summary>Default <see cref="IActionRegistry"/> built from the actions registered in DI.</summary>
public sealed partial class ActionRegistry : IActionRegistry
{
    private readonly Dictionary<string, IRadialAction> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new instance of the <see cref="ActionRegistry"/> class.</summary>
    /// <param name="actions">All registered actions. Duplicate ids keep the first registration and log a warning.</param>
    /// <param name="logger">Logger.</param>
    public ActionRegistry(IEnumerable<IRadialAction> actions, ILogger<ActionRegistry> logger)
    {
        ArgumentNullException.ThrowIfNull(actions);
        foreach (var action in actions)
        {
            if (!_byId.TryAdd(action.Id, action))
            {
                LogDuplicate(logger, action.Id, action.GetType().FullName);
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyCollection<IRadialAction> All => _byId.Values;

    /// <inheritdoc />
    public bool TryGet(string id, [NotNullWhen(true)] out IRadialAction? action) => _byId.TryGetValue(id, out action);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Duplicate action id {ActionId} from {ActionType} ignored")]
    private static partial void LogDuplicate(ILogger logger, string actionId, string? actionType);
}
