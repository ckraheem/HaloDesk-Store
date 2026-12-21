using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary><c>window.topmost</c>: toggles always-on-top.</summary>
public sealed class WindowTopmostAction : WindowAction
{
    /// <summary>Initializes a new instance of the <see cref="WindowTopmostAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    public WindowTopmostAction(IWindowManager windows)
        : base(windows)
    {
    }

    /// <inheritdoc />
    public override string Id => "window.topmost";

    /// <inheritdoc />
    public override string Title => "Always on top";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args)
    {
        var topmost = !window.IsTopmost;
        return ToResult(Windows.SetTopmost(window.Hwnd, topmost), new ActionResult(true, topmost ? "Always on top: on" : "Always on top: off"));
    }
}
