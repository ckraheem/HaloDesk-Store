using HaloDesk.Core.Actions;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary>
/// <c>window.nextMonitor</c>: moves the window to the next monitor (left to right, wrapping), keeping its size and position
/// proportional to the work area. A maximized window stays maximized.
/// </summary>
public sealed class WindowNextMonitorAction : WindowAction
{
    private readonly IScreenCapture _screen;

    /// <summary>Initializes a new instance of the <see cref="WindowNextMonitorAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    /// <param name="screen">Monitor layout.</param>
    public WindowNextMonitorAction(IWindowManager windows, IScreenCapture screen)
        : base(windows) => _screen = screen;

    /// <inheritdoc />
    public override string Id => "window.nextMonitor";

    /// <inheritdoc />
    public override string Title => "Next monitor";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args)
    {
        if (WindowLayout.NextMonitor(_screen.GetMonitors(), window.Bounds) is not { } next)
        {
            return ActionResult.Fail("Only one monitor is connected.");
        }

        var target = WindowLayout.MoveProportional(window.Bounds, window.WorkArea, next.WorkArea);
        return ToResult(Windows.SetBounds(window.Hwnd, target, maximizeAfter: window.IsMaximized), ActionResult.Ok);
    }
}
