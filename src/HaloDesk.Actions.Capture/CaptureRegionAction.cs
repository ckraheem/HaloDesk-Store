using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary><c>capture.region</c>: dims every monitor, lets the user drag a rectangle, and opens it in the editor.</summary>
public sealed class CaptureRegionAction : CaptureAction
{
    internal CaptureRegionAction(SnapService snap)
        : base(snap)
    {
    }

    /// <inheritdoc />
    public override string Id => "capture.region";

    /// <inheritdoc />
    public override string Title => "Snap region";

    /// <inheritdoc />
    public override string Icon => "";

    private protected override Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct) =>
        snap.CaptureRegionAsync(ct);
}
