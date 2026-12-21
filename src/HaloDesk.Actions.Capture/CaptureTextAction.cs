using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary>
/// <c>capture.text</c>: drag a region and its text is copied to the clipboard, read by the OCR built into Windows. Args:
/// <c>language</c> (e.g. <c>en-US</c> or <c>ar</c>; default: the Windows display languages); <c>output</c> = <c>view</c> also
/// opens the text in the viewer.
/// </summary>
public sealed class CaptureTextAction : CaptureAction
{
    internal CaptureTextAction(SnapService snap)
        : base(snap)
    {
    }

    /// <inheritdoc />
    public override string Id => "capture.text";

    /// <inheritdoc />
    public override string Title => "Text from screen";

    /// <inheritdoc />
    public override string Icon => "\uE8D3";

    private protected override Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct) =>
        snap.CaptureTextAsync(
            ActionArgs.Get(args, "language"),
            string.Equals(ActionArgs.Get(args, "output"), "view", StringComparison.OrdinalIgnoreCase),
            ct);
}
