using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Actions;

/// <summary>Everything captured about the user's environment just before the ring was shown.</summary>
/// <param name="ForegroundProcessName">Process name of the foreground window, without extension (e.g. <c>notepad</c>).</param>
/// <param name="ForegroundWindowTitle">Title of the foreground window. Never log this above Debug level.</param>
/// <param name="ForegroundHwnd">Handle of the foreground window; focus is restored to it before an action runs.</param>
/// <param name="SelectedFiles">Files selected in Explorer or on the Desktop; may be empty.</param>
/// <param name="ClipboardText">Current clipboard text, if known.</param>
/// <param name="CursorScreenPosition">Cursor position in physical pixels.</param>
/// <param name="MonitorWorkArea">Work area of the monitor under the cursor, in physical pixels.</param>
public sealed record ActionContext(
    string ForegroundProcessName,
    string ForegroundWindowTitle,
    nint ForegroundHwnd,
    IReadOnlyList<string> SelectedFiles,
    string? ClipboardText,
    Point CursorScreenPosition,
    Rect MonitorWorkArea)
{
    /// <summary>Gets an empty context, useful for tests and search.</summary>
    public static ActionContext Empty { get; } = new(string.Empty, string.Empty, 0, [], null, default, Rect.Empty);
}
