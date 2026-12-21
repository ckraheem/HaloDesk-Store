using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Windowing;

/// <summary><c>window.minimizeOthers</c>: minimizes every other app window and keeps this one in front.</summary>
public sealed class WindowMinimizeOthersAction : WindowAction
{
    /// <summary>Initializes a new instance of the <see cref="WindowMinimizeOthersAction"/> class.</summary>
    /// <param name="windows">Window manager.</param>
    public WindowMinimizeOthersAction(IWindowManager windows)
        : base(windows)
    {
    }

    /// <inheritdoc />
    public override string Id => "window.minimizeOthers";

    /// <inheritdoc />
    public override string Title => "Minimize others";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override ActionResult Execute(ManagedWindow window, IReadOnlyDictionary<string, string> args)
    {
        var count = Windows.MinimizeAllExcept(window.Hwnd);
        return new ActionResult(true, count switch
        {
            0 => "No other windows to minimize",
            1 => "Minimized 1 window",
            _ => string.Create(CultureInfo.InvariantCulture, $"Minimized {count} windows"),
        });
    }
}
