using HaloDesk.Core.Actions;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary><c>window.snap</c>: moves the window to a half of its monitor's work area, or centers it at 70 % (<c>position</c> argument).</summary>
public sealed class WindowSnapAction : WindowAction
{
    /// <summary>Initializes a new instance of the <see cref="WindowSnapAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    public WindowSnapAction(IWindowManager windows)
        : base(windows)
    {
    }

    /// <inheritdoc />
    public override string Id => "window.snap";

    /// <inheritdoc />
    public override string Title => "Snap window";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args)
    {
        var text = ActionArgs.Get(args, "position") ?? "left";
        if (!WindowLayout.TryParse(text, out var position))
        {
            return ActionResult.Fail($"Unknown position \"{text}\". Use left, right, top, bottom or center.");
        }

        return ToResult(Windows.SetBounds(window.Hwnd, WindowLayout.Snap(window.WorkArea, position)), ActionResult.Ok);
    }
}
