using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Core.Imaging;
using HaloDesk.Core.Platform;
using Rect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Capture.Selection;

/// <summary>
/// Lets the user pick a color from a frozen screenshot of every monitor, with a magnifier at the pointer. One borderless window
/// covers each monitor at 1:1 physical pixels (like <see cref="RegionSelector"/>), so the picked pixel is exactly the one under
/// the pointer, on any DPI.
/// </summary>
internal sealed class ColorPicker
{
    private readonly IScreenCapture _screen;
    private readonly PixelBuffer _pixels;
    private readonly Rect _virtualScreen;
    private readonly List<ColorPickWindow> _open = [];
    private readonly TaskCompletionSource<uint?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ColorPicker(IScreenCapture screen, PixelBuffer pixels, Rect virtualScreen)
    {
        _screen = screen;
        _pixels = pixels;
        _virtualScreen = virtualScreen;
    }

    /// <summary>Raised when the pointer moves; the windows redraw the magnifier.</summary>
    public event EventHandler? PointerMoved;

    /// <summary>Shows the picker windows and waits for a click. Call on the UI thread.</summary>
    /// <param name="screen">Screen access.</param>
    /// <param name="windows">Window helpers.</param>
    /// <param name="monitors">Monitors, as captured.</param>
    /// <param name="pixels">Frozen screenshot of the whole virtual screen.</param>
    /// <param name="virtualScreen">Bounds of <paramref name="pixels"/>.</param>
    /// <param name="palette">Theme for the label.</param>
    /// <returns>The picked color as 0xAARRGGBB, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<uint?> PickAsync(IScreenCapture screen, IWindowService windows, IReadOnlyList<MonitorInfo> monitors, PixelBuffer pixels, Rect virtualScreen, EditorPalette palette)
    {
        var picker = new ColorPicker(screen, pixels, virtualScreen);
        picker.Show(windows, monitors, palette);
        return picker._result.Task;
    }

    /// <summary>Gets the pointer position in physical virtual-screen pixels.</summary>
    /// <returns>The position.</returns>
    public Core.Geometry.Point Pointer() => _screen.GetCursorPosition();

    /// <summary>Gets the color under the pointer.</summary>
    /// <returns>0xAARRGGBB.</returns>
    public uint ColorUnderPointer()
    {
        var p = Pointer();
        var x = Math.Clamp(p.X - _virtualScreen.Left, 0, _pixels.Width - 1);
        var y = Math.Clamp(p.Y - _virtualScreen.Top, 0, _pixels.Height - 1);
        return _pixels.GetPixel(x, y);
    }

    /// <summary>Tells the windows the pointer moved.</summary>
    public void OnPointerMoved() => PointerMoved?.Invoke(this, EventArgs.Empty);

    /// <summary>Picks the color under the pointer.</summary>
    public void Pick() => Complete(ColorUnderPointer());

    /// <summary>Cancels.</summary>
    public void Cancel() => Complete(null);

    /// <summary>Cancels once none of the windows is active (e.g. Alt+Tab).</summary>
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

    private void Show(IWindowService windows, IReadOnlyList<MonitorInfo> monitors, EditorPalette palette)
    {
        var screenshot = Imaging.BitmapConversions.ToBitmapSource(_pixels);
        var cursor = _screen.GetCursorPosition();
        ColorPickWindow? underCursor = null;
        foreach (var monitor in monitors)
        {
            var slice = new CroppedBitmap(
                screenshot,
                new Int32Rect(monitor.Bounds.Left - _virtualScreen.Left, monitor.Bounds.Top - _virtualScreen.Top, monitor.Bounds.Width, monitor.Bounds.Height));
            slice.Freeze();

            var window = new ColorPickWindow(this, monitor, slice, palette) { Windows = windows };
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            windows.MakeToolWindow(hwnd);
            windows.SetBounds(hwnd, monitor.Bounds, topmost: true);
            window.Show();
            windows.SetBounds(hwnd, monitor.Bounds, topmost: true);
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
            windows.BringToForeground(new WindowInteropHelper(target).Handle);
            target.Focus();
        }

        OnPointerMoved();
    }

    private void Complete(uint? result)
    {
        if (_result.Task.IsCompleted)
        {
            return;
        }

        foreach (var window in _open)
        {
            window.Close();
        }

        _open.Clear();
        _result.TrySetResult(result);
    }
}
