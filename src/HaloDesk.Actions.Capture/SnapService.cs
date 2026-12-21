using System.Windows;
using System.Windows.Threading;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Actions.Capture.Imaging;
using HaloDesk.Actions.Capture.Selection;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Imaging;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Point = HaloDesk.Core.Geometry.Point;
using Rect = HaloDesk.Core.Geometry.Rect;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Capture;

/// <summary>
/// Runs a capture: grabs the screen, lets the user pick a region when needed, then opens the annotation editor. Safe to call from
/// any thread; the windows are created on the UI thread.
/// </summary>
internal sealed partial class SnapService
{
    /// <summary>Time for the ring (just hidden) and any fading menus to leave the screen before the screenshot.</summary>
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(120);

    private readonly SnapServices _services;
    private readonly ILogger<SnapService> _logger;
    private int _selecting;

    public SnapService(SnapServices services, ILogger<SnapService> logger)
    {
        _services = services;
        _logger = logger;
    }

    /// <summary>Captures the monitors as they are now, lets the user drag a region, and opens it in the editor.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success or cancel, otherwise an error message.</returns>
    public async Task<string?> CaptureRegionAsync(CancellationToken ct)
    {
        var pick = await SelectRegionAsync(ct).ConfigureAwait(false);
        if (pick.Pixels is { } pixels && pick.Monitor is { } monitor)
        {
            await OpenEditorAsync(pixels, monitor, pick.TakenAt).ConfigureAwait(false);
        }

        return pick.Error;
    }

    /// <summary>Lets the user drag a region and copies the text in it (Windows OCR) to the clipboard.</summary>
    /// <param name="language">OCR language tag, or <see langword="null"/> for the Windows display languages.</param>
    /// <param name="view">Also open the text in the viewer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success or cancel, otherwise an error message.</returns>
    public async Task<string?> CaptureTextAsync(string? language, bool view, CancellationToken ct)
    {
        var pick = await SelectRegionAsync(ct).ConfigureAwait(false);
        if (pick.Pixels is not { } pixels)
        {
            return pick.Error;
        }

        var (text, error) = await TextRecognition.RecognizeAsync(pixels, language).ConfigureAwait(false);
        if (error is not null)
        {
            return error;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return "No text was found in that area.";
        }

        if (_services.Clipboard is null || !await _services.Clipboard.SetTextAsync(text, ct).ConfigureAwait(false))
        {
            return "The clipboard is busy. Try again.";
        }

        var lines = text.Split('\n').Length;
        LogTextRecognized(_logger, lines);
        if (view && _services.Viewer is { } viewer)
        {
            return await viewer.ShowAsync(new ViewerContent("Text from screen", text, ContentKind.Text), ct).ConfigureAwait(false);
        }

        _services.Toast.Show(lines == 1 ? "Copied 1 line of text" : $"Copied {lines} lines of text", ToastKind.Success);
        return null;
    }

    /// <summary>Freezes the screen, lets the user click a pixel and copies its color.</summary>
    /// <param name="format"><c>hex</c>, <c>rgb</c> or <c>hsl</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success or cancel, otherwise an error message.</returns>
    public async Task<string?> PickColorAsync(string? format, CancellationToken ct)
    {
        if (Interlocked.Exchange(ref _selecting, 1) == 1)
        {
            return null;
        }

        try
        {
            await Task.Delay(SettleDelay, ct).ConfigureAwait(false);
            var monitors = _services.Screen.GetMonitors();
            if (monitors.Count == 0)
            {
                return "No monitors were found.";
            }

            var virtualScreen = MonitorInfo.VirtualScreen(monitors);
            var frozen = _services.Screen.Capture(virtualScreen);
            var color = await UiDispatcher().InvokeAsync(() => ColorPicker.PickAsync(
                _services.Screen,
                _services.Windows,
                monitors,
                frozen,
                virtualScreen,
                _services.Palette)).Task.Unwrap().ConfigureAwait(false);
            if (color is not { } argb)
            {
                return null;
            }

            var text = ColorText.Format(argb, format);
            if (_services.Clipboard is null || !await _services.Clipboard.SetTextAsync(text, ct).ConfigureAwait(false))
            {
                return "The clipboard is busy. Try again.";
            }

            _services.Toast.Show($"Copied {text}", ToastKind.Success);
            return null;
        }
        finally
        {
            Volatile.Write(ref _selecting, 0);
        }
    }

    /// <summary>Captures the monitors as they are now and lets the user drag a region.</summary>
    /// <returns>The region's pixels and monitor, or neither (cancelled, or with an error).</returns>
    private async Task<RegionPick> SelectRegionAsync(CancellationToken ct)
    {
        // A second hotkey press while the selection is up is ignored.
        if (Interlocked.Exchange(ref _selecting, 1) == 1)
        {
            return default;
        }

        try
        {
            await Task.Delay(SettleDelay, ct).ConfigureAwait(false);
            var takenAt = DateTime.Now;
            var monitors = _services.Screen.GetMonitors();
            if (monitors.Count == 0)
            {
                return new RegionPick(null, null, takenAt, "No monitors were found.");
            }

            var virtualScreen = MonitorInfo.VirtualScreen(monitors);
            var frozen = _services.Screen.Capture(virtualScreen);
            var dispatcher = UiDispatcher();

            var region = await dispatcher.InvokeAsync(() => RegionSelector.SelectAsync(
                _services.Screen,
                _services.Windows,
                monitors,
                BitmapConversions.ToBitmapSource(frozen),
                virtualScreen,
                _services.Palette)).Task.Unwrap().ConfigureAwait(false);
            if (region is not { } selected)
            {
                LogCancelled(_logger);
                return default;
            }

            var pixels = frozen.Crop(selected.Offset(-virtualScreen.Left, -virtualScreen.Top));
            return pixels is null
                ? new RegionPick(null, null, takenAt, "The selected area is outside the screen.")
                : new RegionPick(pixels, MonitorInfo.ForRegion(monitors, selected), takenAt, null);
        }
        finally
        {
            Volatile.Write(ref _selecting, 0);
        }
    }

    /// <summary>Captures one monitor (the one under <paramref name="cursor"/>) or all of them.</summary>
    /// <param name="cursor">Cursor position when the ring opened.</param>
    /// <param name="allMonitors">Whether to capture the whole virtual screen.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success, otherwise an error message.</returns>
    public async Task<string?> CaptureScreenAsync(Point cursor, bool allMonitors, CancellationToken ct)
    {
        await Task.Delay(SettleDelay, ct).ConfigureAwait(false);
        var takenAt = DateTime.Now;
        var monitors = _services.Screen.GetMonitors();
        if (monitors.Count == 0)
        {
            return "No monitors were found.";
        }

        var monitor = MonitorInfo.ForRegion(monitors, new Rect(cursor.X, cursor.Y, 1, 1));
        var bounds = allMonitors ? MonitorInfo.VirtualScreen(monitors) : monitor.Bounds;
        await OpenEditorAsync(_services.Screen.Capture(bounds), monitor, takenAt).ConfigureAwait(false);
        return null;
    }

    /// <summary>Captures the window that was in front when the ring opened.</summary>
    /// <param name="hwnd">That window.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> on success, otherwise an error message.</returns>
    public async Task<string?> CaptureWindowAsync(nint hwnd, CancellationToken ct)
    {
        await Task.Delay(SettleDelay, ct).ConfigureAwait(false);
        var takenAt = DateTime.Now;
        var monitors = _services.Screen.GetMonitors();
        if (monitors.Count == 0)
        {
            return "No monitors were found.";
        }

        if (_services.Screen.GetWindowBounds(hwnd) is not { } window)
        {
            return "That window is minimized or closed.";
        }

        // Only the part of the window that is on a screen can be captured.
        var bounds = window.Intersect(MonitorInfo.VirtualScreen(monitors));
        if (bounds.IsEmpty)
        {
            return "That window is off screen.";
        }

        await OpenEditorAsync(_services.Screen.Capture(bounds), MonitorInfo.ForRegion(monitors, bounds), takenAt).ConfigureAwait(false);
        return null;
    }

    private static Dispatcher UiDispatcher() =>
        Application.Current?.Dispatcher ?? throw new InvalidOperationException("Screen capture needs the HaloDesk UI thread.");

    private async Task OpenEditorAsync(PixelBuffer pixels, MonitorInfo monitor, DateTime takenAt)
    {
        LogCaptured(_logger, pixels.Width, pixels.Height, monitor.Dpi * 100 / 96);
        await UiDispatcher().InvokeAsync(() =>
        {
            var viewModel = new EditorViewModel(BitmapConversions.ToBitmapSource(pixels), monitor.Scale, takenAt, _services);
            var window = new EditorWindow(viewModel, _services.Palette, _services.Windows);
            window.ShowOn(monitor);
        });
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Screenshot {Width}×{Height} taken (monitor at {Scale}% scale)")]
    private static partial void LogCaptured(ILogger logger, int width, int height, uint scale);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Region selection cancelled")]
    private static partial void LogCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Text recognized from the screen ({Lines} lines)")]
    private static partial void LogTextRecognized(ILogger logger, int lines);

    /// <summary>A selected region's pixels, or the reason there are none.</summary>
    private readonly record struct RegionPick(PixelBuffer? Pixels, MonitorInfo? Monitor, DateTime TakenAt, string? Error);
}
