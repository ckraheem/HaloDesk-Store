using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary><c>capture.screen</c>: the monitor under the cursor, or every monitor with <c>"scope": "all"</c>.</summary>
public sealed class CaptureScreenAction : CaptureAction
{
    internal CaptureScreenAction(SnapService snap)
        : base(snap)
    {
    }

    /// <inheritdoc />
    public override string Id => "capture.screen";

    /// <inheritdoc />
    public override string Title => "Snap screen";

    /// <inheritdoc />
    public override string Icon => "";

    private protected override Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var scope = ActionArgs.Get(args, "scope") ?? "monitor";
        if (!scope.Equals("monitor", StringComparison.OrdinalIgnoreCase) && !scope.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult<string?>($"Unknown scope \"{scope}\". Use \"monitor\" or \"all\".");
        }

        return snap.CaptureScreenAsync(context.CursorScreenPosition, scope.Equals("all", StringComparison.OrdinalIgnoreCase), ct);
    }
}
