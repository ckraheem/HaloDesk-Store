using HaloDesk.Core.Geometry;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>The foreground window, cursor and monitor captured just before the ring opens.</summary>
/// <param name="Hwnd">Foreground window handle.</param>
/// <param name="ProcessName">Process name without extension, or empty if it could not be read.</param>
/// <param name="WindowTitle">Window title. Never log above Debug.</param>
/// <param name="WindowClass">Window class name, e.g. <c>CabinetWClass</c> for Explorer.</param>
/// <param name="Cursor">Cursor position in physical pixels.</param>
/// <param name="WorkArea">Work area of the monitor under the cursor, in physical pixels.</param>
/// <param name="MonitorDpi">Effective DPI of that monitor (96 = 100 %).</param>
public sealed record ForegroundSnapshot(
    nint Hwnd,
    string ProcessName,
    string WindowTitle,
    string WindowClass,
    Point Cursor,
    Rect WorkArea,
    uint MonitorDpi);
