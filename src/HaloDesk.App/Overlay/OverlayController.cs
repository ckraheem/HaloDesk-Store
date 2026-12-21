using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using HaloDesk.App.Execution;
using HaloDesk.App.Theming;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Rings;
using HaloDesk.Platform.Windows.Hotkeys;
using HaloDesk.Platform.Windows.Shell;
using HaloDesk.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;
using Point = HaloDesk.Core.Geometry.Point;
using Rect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.App.Overlay;

/// <summary>
/// Owns the single overlay window: captures context, resolves the ring, places and shows it, hides it and hands picked
/// actions to the <see cref="ActionRunner"/>. Runs on the UI thread.
/// </summary>
internal sealed partial class OverlayController
{
    /// <summary>How long to wait for Explorer to report its selection (AGENTS.md §6).</summary>
    private static readonly TimeSpan SelectionTimeout = TimeSpan.FromMilliseconds(300);

    /// <summary>Releasing within this distance of the center (the center button) leaves the ring open instead of picking a slice.</summary>
    private const double GestureDeadZoneDips = HaloDesk.UI.Rings.HaloRing.InnerRadius - 4;

    private readonly OverlayViewModel _viewModel;
    private readonly IForegroundCapture _capture;
    private readonly IExplorerSelection _selection;
    private readonly IClipboardMonitor _clipboard;
    private readonly IRingResolver _resolver;
    private readonly IFocusService _focus;
    private readonly ActionRunner _runner;
    private readonly IConfigStore _config;
    private readonly IActionRegistry _registry;
    private readonly IHotkeyService _hotkeys;
    private readonly ILogger<OverlayController> _logger;
    private OverlayWindow? _window;
    private bool _opening;

    /// <summary>The open ring's gesture, while gesture mode waits for the trigger to be released.</summary>
    private Gesture? _gesture;
    private (int X, int Y)? _pointerItem;
    private readonly Shell.IdleTrimmer _idle;
    private readonly Notifications.ToastService _jobs;
    private DispatcherTimer? _gestureTimer;

    public OverlayController(
        OverlayViewModel viewModel,
        IForegroundCapture capture,
        IExplorerSelection selection,
        IClipboardMonitor clipboard,
        IRingResolver resolver,
        IFocusService focus,
        ActionRunner runner,
        IConfigStore config,
        IActionRegistry registry,
        IHotkeyService hotkeys,
        Shell.IdleTrimmer idle,
        Notifications.ToastService jobs,
        ILogger<OverlayController> logger)
    {
        _viewModel = viewModel;
        _capture = capture;
        _selection = selection;
        _clipboard = clipboard;
        _resolver = resolver;
        _focus = focus;
        _runner = runner;
        _config = config;
        _registry = registry;
        _hotkeys = hotkeys;
        _logger = logger;
        _idle = idle;
        _jobs = jobs;
    }

    /// <summary>Creates the hidden overlay window once and renders it off-screen so the first real open is fast.</summary>
    public void Initialize()
    {
        _viewModel.Load(_config.Rings.Default, ActionContext.Empty, _config.Rings);
        _window = new OverlayWindow(_viewModel, _capture.GetCursorPosition);
        _window.Deactivated += (_, _) => Close(restoreFocus: false, "deactivated");
        _window.DismissRequested += (_, _) => Close(restoreFocus: true, "dismissed");
        _viewModel.ActionRequested += OnActionRequested;
        _jobs.ActiveJobChanged += (_, _) => ShowJob();

        // Warm-up: build the visual tree without showing anything to the user.
        var size = OverlayPlacement.DipsToPixels(OverlayWindow.SizeDips, 96);
        _window.ShowAt(new Rect(-32000, -32000, size, size), ThemePalette.Resolve(_config.Settings), animate: false, activate: false);
        _window.Dispatcher.BeginInvoke(() => _window.HideOverlay(), DispatcherPriority.ContextIdle);
        _idle.Schedule();
    }

    /// <summary>Opens the ring at the cursor, or closes it if it is already open.</summary>
    /// <param name="e">Hotkey timing.</param>
    public async void Toggle(HotkeyPressedEventArgs e)
    {
        if (_window is null || _opening)
        {
            return;
        }

        if (_window.IsShown)
        {
            Close(restoreFocus: true, "hotkey");
            return;
        }

        _opening = true;
        try
        {
            await OpenAsync(e).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Opening the ring must never crash the app; log and carry on.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogOpenFailed(_logger, ex);
        }
        finally
        {
            _opening = false;
        }
    }

    /// <summary>
    /// Runs an action straight from a hotkey, without showing the ring (e.g. <c>captureHotkey</c> → <c>capture.region</c>).
    /// The context is the foreground window and cursor at the time of the key press; there is no Explorer selection lookup.
    /// </summary>
    /// <param name="actionId">Action id.</param>
    public async void RunDirect(string actionId)
    {
        if (!_registry.TryGet(actionId, out var action))
        {
            LogUnknownDirectAction(_logger, actionId);
            return;
        }

        ActionContext context;
        if (_window is { IsShown: true })
        {
            // The ring is open: use the window it was opened over (the runner restores focus to it).
            context = _viewModel.Context;
            LogClosed(_logger, "direct action");
            _window.HideOverlay();
            _idle.Schedule();
        }
        else
        {
            var snapshot = _capture.Capture();
            context = new ActionContext(snapshot.ProcessName, snapshot.WindowTitle, snapshot.Hwnd, [], _clipboard.LastText, snapshot.Cursor, snapshot.WorkArea);
        }

        await _runner.RunAsync(action, new Dictionary<string, string>(), context).ConfigureAwait(true);
    }

    private async Task OpenAsync(HotkeyPressedEventArgs e)
    {
        var pointerItem = _pointerItem;
        _pointerItem = null;
        var snapshot = _capture.Capture();
        if (snapshot.Hwnd == _window!.Handle)
        {
            return;
        }

        // Only Explorer windows and the Desktop pay for the selection lookup; other apps (and the clipboard hotkey) skip it.
        IReadOnlyList<string> selection = [];
        if (e.Name != HotkeyNames.Clipboard && _selection.IsShellWindow(snapshot.WindowClass))
        {
            var started = Stopwatch.GetTimestamp();
            selection = await _selection.GetSelectedFilesAsync(snapshot.Hwnd, snapshot.WindowClass, SelectionTimeout).ConfigureAwait(true);

            // Alt+Right-click acts on the item under the pointer: on the whole selection if the item is part of it, else on that item.
            if (e.Name == HotkeyNames.AltRight && pointerItem is { } at
                && await _selection.GetItemAtAsync(snapshot.Hwnd, snapshot.WindowClass, at.X, at.Y, SelectionTimeout).ConfigureAwait(true) is { } item
                && !selection.Contains(item, StringComparer.OrdinalIgnoreCase))
            {
                selection = [item];
            }

            var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            LogSelection(_logger, selection.Count, elapsedMs);
        }

        var rings = _config.Rings;
        // The clipboard hotkey always opens the Clipboard ring; the main hotkey resolves the ring from the context.
        var ring = e.Name == HotkeyNames.Clipboard && rings.Find(RingDefinition.ClipboardName) is { } clipboardRing
            ? clipboardRing
            : _resolver.Resolve(rings, snapshot.ProcessName, selection);
        LogContext(_logger, snapshot.ProcessName, ring.Name);

        var context = new ActionContext(
            snapshot.ProcessName,
            snapshot.WindowTitle,
            snapshot.Hwnd,
            selection,
            _clipboard.LastText,
            snapshot.Cursor,
            snapshot.WorkArea);
        _viewModel.Load(ring, context, rings);

        var size = OverlayPlacement.DipsToPixels(OverlayWindow.SizeDips, snapshot.MonitorDpi);
        var bounds = OverlayPlacement.CenterOnCursor(snapshot.Cursor, size, size, snapshot.WorkArea);

        var settings = _config.Settings;
        var animate = !settings.ReduceMotion && SystemParameters.ClientAreaAnimation;
        _window.ShowAt(bounds, ThemePalette.Resolve(settings), animate);
        _focus.BringToForeground(_window.Handle);
        MeasureFirstFrame(e, snapshot.MonitorDpi);

        if (settings.GestureMode)
        {
            BeginGesture(e, bounds, snapshot.MonitorDpi);
        }
    }

    /// <summary>
    /// Alt+Right-click: brings the window under the pointer to the front (the click itself never reached it), then opens the
    /// ring for the file under the pointer there.
    /// </summary>
    /// <param name="x">Screen X in physical pixels.</param>
    /// <param name="y">Screen Y in physical pixels.</param>
    /// <param name="window">The top-level window under the pointer.</param>
    public async void OpenAtItem(int x, int y, nint window)
    {
        if (_window is { IsShown: true })
        {
            Close(restoreFocus: false, "alt-right");
        }

        if (!await BringToFrontAsync(window).ConfigureAwait(true))
        {
            return;
        }

        _pointerItem = (x, y);
        Toggle(new HotkeyPressedEventArgs(HotkeyNames.AltRight, Stopwatch.GetTimestamp(), Environment.TickCount));
    }

    /// <summary>
    /// Brings another app's window to the front and waits until Windows reports it there: the change arrives a few milliseconds
    /// later, and a ring opened before that would act on the window that was in front.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <returns><see langword="false"/> if the ring is already opening. A window that refuses the focus still counts as done.</returns>
    private async Task<bool> BringToFrontAsync(nint window)
    {
        if (_opening)
        {
            return false;
        }

        _opening = true;
        try
        {
            _ = await _focus.RestoreAsync(window, CancellationToken.None).ConfigureAwait(true);
            return true;
        }
        finally
        {
            _opening = false;
        }
    }

    /// <summary>
    /// The mouse trigger was held: opens the ring for the window under the pointer. That press never reached the window, so it
    /// is brought to the front first, as a click would have done; otherwise the ring would act on whatever was in front.
    /// </summary>
    /// <param name="window">The top-level window under the pointer, or 0 to use the window in front.</param>
    public async void OpenFromMouse(nint window)
    {
        if (window != 0 && _window is { IsShown: false } && !await BringToFrontAsync(window).ConfigureAwait(true))
        {
            return;
        }

        Toggle(new HotkeyPressedEventArgs(HotkeyNames.Mouse, Stopwatch.GetTimestamp(), Environment.TickCount));
    }

    /// <summary>
    /// Gesture mode: the mouse trigger was released (<see cref="Platform.Windows.Input.MouseTrigger"/>). Runs the slice the
    /// pointer points at, if the ring was opened by that trigger.
    /// </summary>
    public void OnMouseTriggerReleased()
    {
        if (_gesture is { VirtualKey: null })
        {
            EndGesture(pick: true);
        }
    }

    private void BeginGesture(HotkeyPressedEventArgs e, Rect bounds, uint dpi)
    {
        var center = new Point(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        int? key = e.Name == HotkeyNames.Mouse ? null : _hotkeys.GetRegistered(e.Name)?.VirtualKey;
        if (e.Name != HotkeyNames.Mouse && key is null)
        {
            return;
        }

        _gesture = new Gesture(center, OverlayPlacement.DipsToPixels(GestureDeadZoneDips, dpi), key);
        _window!.GestureActive = true;
        if (key is { } vk)
        {
            // RegisterHotKey reports only the press; watch the key to see when it is let go.
            _gestureTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(15), DispatcherPriority.Input, (_, _) =>
            {
                if (_gesture is { VirtualKey: { } watched } && !Platform.Windows.Input.KeyboardState.IsDown(watched))
                {
                    EndGesture(pick: true);
                }
            }, _window!.Dispatcher);
            _gestureTimer.Start();
        }
    }

    /// <summary>Ends the gesture; with <paramref name="pick"/>, runs the slice in the pointer's direction (or leaves the ring open near the center).</summary>
    private void EndGesture(bool pick)
    {
        _gestureTimer?.Stop();
        if (_gesture is not { } gesture)
        {
            return;
        }

        _gesture = null;
        if (_window is not null)
        {
            _window.GestureActive = false;
        }

        if (!pick || _window is not { IsShown: true })
        {
            return;
        }

        var cursor = _capture.GetCursorPosition();
        var slice = RadialHitTest.SliceAt(cursor.X - gesture.Center.X, cursor.Y - gesture.Center.Y, _viewModel.Slices.Count, gesture.DeadZone);
        LogGesture(_logger, slice is null ? "center" : "slice");
        if (slice is { } index)
        {
            _viewModel.InvokeIndex(index + 1);
        }
    }

    private void Close(bool restoreFocus, string reason)
    {
        if (_window is null || !_window.IsShown)
        {
            return;
        }

        EndGesture(pick: false);
        LogClosed(_logger, reason);
        _window.HideOverlay();
        _idle.Schedule();
        if (restoreFocus)
        {
            _ = _focus.RestoreAsync(_viewModel.Context.ForegroundHwnd, CancellationToken.None);
        }
    }

    private async void OnActionRequested(object? sender, SliceViewModel slice)
    {
        if (slice.Action is null || _window is null)
        {
            return;
        }

        EndGesture(pick: false);
        LogClosed(_logger, "action");
        _window.HideOverlay();
        _idle.Schedule();
        await _runner.RunAsync(slice.Action, slice.Item.Args ?? new Dictionary<string, string>(), _viewModel.Context).ConfigureAwait(true);
    }

    /// <summary>A running job (a batch conversion, a command) shows as an arc and a line in the ring's center.</summary>
    private void ShowJob()
    {
        _window?.SetProgress(_jobs.ActiveJob is { } job
            ? (job.Total > 0 ? (double)job.Done / job.Total : 0, job.Total > 1 ? $"{job.Title} · {job.Done} of {job.Total}" : job.Title)
            : null);
    }

    private void MeasureFirstFrame(HotkeyPressedEventArgs e, uint dpi)
    {
        void OnRendering(object? sender, EventArgs args)
        {
            CompositionTarget.Rendering -= OnRendering;
            var hotkeyToFrameMs = Stopwatch.GetElapsedTime(e.Timestamp).TotalMilliseconds;
            var inputToFrameMs = unchecked(Environment.TickCount - e.MessageTime);
            LogLatency(_logger, hotkeyToFrameMs, inputToFrameMs, dpi * 100 / 96);
        }

        CompositionTarget.Rendering += OnRendering;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ring visible {HotkeyToFrameMs:F1} ms after WM_HOTKEY ({InputToFrameMs} ms after key press) at {Scale}% scale")]
    private static partial void LogLatency(ILogger logger, double hotkeyToFrameMs, int inputToFrameMs, uint scale);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Ring closed ({Reason})")]
    private static partial void LogClosed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Ring \"{Ring}\" opened over {ProcessName}")]
    private static partial void LogContext(ILogger logger, string processName, string ring);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Explorer selection: {Count} item(s) in {ElapsedMs:F1} ms")]
    private static partial void LogSelection(ILogger logger, int count, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hotkey action {ActionId} is not registered")]
    private static partial void LogUnknownDirectAction(ILogger logger, string actionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Opening the ring failed")]
    private static partial void LogOpenFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Gesture released at the {Target}")]
    private static partial void LogGesture(ILogger logger, string target);

    /// <summary>An open ring waiting for its trigger to be released (gesture mode).</summary>
    /// <param name="Center">Ring center in physical pixels.</param>
    /// <param name="DeadZone">Dead-zone radius in physical pixels.</param>
    /// <param name="VirtualKey">The hotkey's main key, or <see langword="null"/> for the mouse trigger.</param>
    private sealed record Gesture(Point Center, int DeadZone, int? VirtualKey);
}
