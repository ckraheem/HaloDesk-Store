using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary><c>capture.window</c>: the window that was in front when the ring opened.</summary>
public sealed class CaptureWindowAction : CaptureAction
{
    internal CaptureWindowAction(SnapService snap)
        : base(snap)
    {
    }

    /// <inheritdoc />
    public override string Id => "capture.window";

    /// <inheritdoc />
    public override string Title => "Snap window";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    private protected override Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct) =>
        context.ForegroundHwnd == 0
            ? Task.FromResult<string?>("No window was in front.")
            : snap.CaptureWindowAsync(context.ForegroundHwnd, ct);
}
