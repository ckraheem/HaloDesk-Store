using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using Point = HaloDesk.Core.Geometry.Point;
using Rect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Capture.Selection;

/// <summary>
/// Lets the user drag a rectangle over a frozen screenshot of every monitor. One borderless window covers each monitor exactly (in
/// physical pixels) and shows that monitor's part of the screenshot at 1:1, so the selection maps to screenshot pixels without
/// any DPI conversion, even on mixed-DPI setups. All coordinates here are physical virtual-screen pixels.
/// </summary>
internal sealed class RegionSelector
{
    /// <summary>Selections smaller than this (in either direction) count as a click, not a drag.</summary>
    public const int MinimumSize = 4;

    private readonly IScreenCapture _screen;
    private readonly IWindowService _windows;
    private readonly IReadOnlyList<MonitorInfo> _monitors;
    private readonly List<RegionSelectWindow> _open = [];
    private readonly TaskCompletionSource<Rect?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Point? _anchor;

    private RegionSelector(IScreenCapture screen, IWindowService windows, IReadOnlyList<MonitorInfo> monitors)
    {
        _screen = screen;
        _windows = windows;
        _monitors = monitors;
    }

    /// <summary>Raised when <see cref="Selection"/> changes.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Gets the current selection, or <see cref="Rect.Empty"/> before the first drag.</summary>
    public Rect Selection { get; private set; }

    /// <summary>Gets a value indicating whether a drag is in progress.</summary>
    public bool IsDragging => _anchor is not null;

    /// <summary>Shows the selection windows and waits for the user. Call on the UI thread.</summary>
    /// <param name="screen">Screen access.</param>
    /// <param name="windows">Window helpers.</param>
    /// <param name="monitors">Monitors, as captured.</param>
    /// <param name="screenshot">Frozen screenshot of the whole virtual screen.</param>
    /// <param name="virtualScreen">Bounds of <paramref name="screenshot"/>.</param>
    /// <param name="palette">Theme for the size label.</param>
    /// <returns>The selected region, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<Rect?> SelectAsync(
        IScreenCapture screen,
        IWindowService windows,
        IReadOnlyList<MonitorInfo> monitors,
        BitmapSource screenshot,
        Rect virtualScreen,
        EditorPalette palette)
    {
        var selector = new RegionSelector(screen, windows, monitors);
        selector.Show(screenshot, virtualScreen, palette);
        return selector._result.Task;
    }

    /// <summary>Starts a drag at the pointer.</summary>
    public void BeginDrag()
    {
        _anchor = _screen.GetCursorPosition();
        Update(Rect.FromCorners(_anchor.Value, _anchor.Value));
    }

    /// <summary>Extends the drag to the pointer.</summary>
    public void ContinueDrag()
    {
        if (_anchor is { } anchor)
        {
            Update(Rect.FromCorners(anchor, _screen.GetCursorPosition()));
        }
    }

    /// <summary>Ends the drag: a real rectangle completes the selection; a click clears it and keeps waiting.</summary>
    public void EndDrag()
    {
        if (_anchor is null)
        {
            return;
        }

        _anchor = null;
        if (Selection.Width >= MinimumSize && Selection.Height >= MinimumSize)
        {
            Complete(Selection);
        }
        else
        {
            Update(Rect.Empty);
        }
    }

    /// <summary>Selects the whole monitor under the pointer.</summary>
    public void SelectMonitorUnderCursor()
    {
        var cursor = _screen.GetCursorPosition();
        Complete(MonitorInfo.ForRegion(_monitors, new Rect(cursor.X, cursor.Y, 1, 1)).Bounds);
    }

    /// <summary>Cancels the selection.</summary>
    public void Cancel() => Complete(null);

    /// <summary>Called when one of the windows loses activation; cancels once none of them is active (e.g. Alt+Tab).</summary>
    public void OnWindowDeactivated()
    {
        Dispatcher.CurrentDispatcher.BeginInvoke(
            () =>
            {
                if (!_result.Task.IsCompleted && !_open.Any(w => w.IsActive))
                {
                    Cancel();
                }
            },
            DispatcherPriority.Input);
    }

    /// <summary>Gets the monitor whose window shows the size label (the one holding the selection's top-left corner).</summary>
    /// <param name="monitor">A monitor.</param>
    /// <returns><see langword="true"/> if that monitor shows the label.</returns>
    public bool ShowsLabel(MonitorInfo monitor) =>
        !Selection.IsEmpty && monitor.Bounds.Contains(new Point(Selection.Left, Selection.Top));

    private void Show(BitmapSource screenshot, Rect virtualScreen, EditorPalette palette)
    {
        var cursor = _screen.GetCursorPosition();
        RegionSelectWindow? underCursor = null;
        foreach (var monitor in _monitors)
        {
            var slice = new CroppedBitmap(
                screenshot,
                new Int32Rect(monitor.Bounds.Left - virtualScreen.Left, monitor.Bounds.Top - virtualScreen.Top, monitor.Bounds.Width, monitor.Bounds.Height));
            slice.Freeze();

            var window = new RegionSelectWindow(this, monitor, slice, palette) { Windows = _windows };
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            _windows.MakeToolWindow(hwnd);
            _windows.SetBounds(hwnd, monitor.Bounds, topmost: true);
            window.Show();
            _windows.SetBounds(hwnd, monitor.Bounds, topmost: true); // Show can apply WPF's own size after a DPI change.
            _open.Add(window);
            if (monitor.Bounds.Contains(cursor))
            {
                underCursor = window;
            }
        }

        var target = underCursor ?? _open.FirstOrDefault();
        if (target is not null)
        {
            target.Activate();
            _windows.BringToForeground(new WindowInteropHelper(target).Handle);
            target.Focus();
        }
    }

    private void Update(Rect selection)
    {
        Selection = selection;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Complete(Rect? result)
    {
        if (_result.Task.IsCompleted)
        {
            return;
        }

        _anchor = null;
        foreach (var window in _open)
        {
            window.Close();
        }

        _open.Clear();
        _result.TrySetResult(result);
    }
}
