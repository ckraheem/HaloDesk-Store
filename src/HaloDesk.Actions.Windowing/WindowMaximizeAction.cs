using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary><c>window.maximize</c>: maximizes the window, or restores it if it is already maximized.</summary>
public sealed class WindowMaximizeAction : WindowAction
{
    /// <summary>Initializes a new instance of the <see cref="WindowMaximizeAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    public WindowMaximizeAction(IWindowManager windows)
        : base(windows)
    {
    }

    /// <inheritdoc />
    public override string Id => "window.maximize";

    /// <inheritdoc />
    public override string Title => "Maximize / restore";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args) =>
        ToResult(Windows.ToggleMaximize(window.Hwnd), new ActionResult(true, window.IsMaximized ? "Restored" : "Maximized"));
}
