using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Capture;

/// <summary>
/// <c>capture.color</c>: freezes the screen with a magnifier at the pointer; a click copies that pixel's color. Args:
/// <c>format</c> = <c>hex</c> (default, <c>#1E90FF</c>), <c>rgb</c> or <c>hsl</c>.
/// </summary>
public sealed class CaptureColorAction : CaptureAction
{
    internal CaptureColorAction(SnapService snap)
        : base(snap)
    {
    }

    /// <inheritdoc />
    public override string Id => "capture.color";

    /// <inheritdoc />
    public override string Title => "Pick color";

    /// <inheritdoc />
    public override string Icon => "\uE790";

    private protected override Task<string?> CaptureAsync(SnapService snap, ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var format = ActionArgs.Get(args, "format") ?? "hex";
        if (format.ToUpperInvariant() is not ("HEX" or "RGB" or "HSL"))
        {
            return Task.FromResult<string?>($"Unknown format \"{format}\". Use \"hex\", \"rgb\" or \"hsl\".");
        }

        return snap.PickColorAsync(format, ct);
    }
}
