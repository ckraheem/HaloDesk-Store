using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using HaloDesk.Actions.Clipboard.History;
using HaloDesk.Actions.Focus;
using HaloDesk.Actions.FileConvert.Watch;
using HaloDesk.App.Execution;
using HaloDesk.App.Hosting;
using HaloDesk.App.Overlay;
using HaloDesk.App.Settings;
using HaloDesk.App.Theming;
using HaloDesk.App.Tour;
using HaloDesk.App.Tray;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Input;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Hotkeys;
using HaloDesk.Platform.Windows.Interop;
using HaloDesk.Platform.Windows.Windowing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HaloDesk.App.Shell;

/// <summary>Wires the tray, hotkey, overlay and settings window together. Runs on the UI thread.</summary>
internal sealed partial class ShellController : IDisposable
{
    private readonly MessageWindow _messageWindow;
    private readonly IHotkeyService _hotkeys;
    private readonly OverlayController _overlay;
    private readonly TrayIconHost _tray;
    private readonly TrayViewModel _trayViewModel;
    private readonly SettingsViewModel _settingsViewModel;
    private readonly ClipboardHistoryService _clipboardHistory;
    private readonly FocusNotifier _focusNotifier;
    private readonly WatchFolderService _watchFolders;
    private readonly IMouseTrigger _mouseTrigger;
    private readonly IStartupRegistration _startup;
    private readonly IForegroundCapture _capture;
    private readonly IdleTrimmer _idle;
    private readonly IConfirmationService _confirmation;
    private readonly IConfigStore _config;
    private readonly IToastService _toast;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ShellController> _logger;

    private SettingsWindow? _settingsWindow;
    private TourWindow? _tourWindow;
    private DesiredHotkeys? _desiredHotkeys;
    private bool _recordingHotkey;
    private AppSettings? _appliedSettings;

    public ShellController(
        MessageWindow messageWindow,
        IHotkeyService hotkeys,
        OverlayController overlay,
        TrayIconHost tray,
        TrayViewModel trayViewModel,
        SettingsViewModel settingsViewModel,
        ClipboardHistoryService clipboardHistory,
        FocusNotifier focusNotifier,
        WatchFolderService watchFolders,
        IMouseTrigger mouseTrigger,
        IStartupRegistration startup,
        IForegroundCapture capture,
        IdleTrimmer idle,
        IConfirmationService confirmation,
        IConfigStore config,
        IToastService toast,
        IHostApplicationLifetime lifetime,
        ILogger<ShellController> logger)
    {
        _messageWindow = messageWindow;
        _hotkeys = hotkeys;
        _overlay = overlay;
        _tray = tray;
        _trayViewModel = trayViewModel;
        _settingsViewModel = settingsViewModel;
        _clipboardHistory = clipboardHistory;
        _focusNotifier = focusNotifier;
        _watchFolders = watchFolders;
        _mouseTrigger = mouseTrigger;
        _startup = startup;
        _capture = capture;
        _idle = idle;
        _confirmation = confirmation;
        _config = config;
        _toast = toast;
        _lifetime = lifetime;
        _logger = logger;
    }

    /// <summary>Starts the shell: tray icon, hidden overlay and global hotkey.</summary>
    public void Start()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var dispatcher = Application.Current.Dispatcher;
        _config.LoadFailed += (_, error) => dispatcher.BeginInvoke(() => OnConfigError(error));
        _config.RingsChanged += (_, _) => dispatcher.BeginInvoke(() => _toast.Show("Rings reloaded", ToastKind.Success));
        _config.SettingsChanged += (_, _) => dispatcher.BeginInvoke(OnSettingsChanged);
        _config.PresetsChanged += (_, _) => dispatcher.BeginInvoke(() => _settingsViewModel.Presets.OnExternalChanged());
        _config.Initialize();
        LogStep(_logger, "config", sw.ElapsedMilliseconds);

        _ = _messageWindow.Handle; // Created on the UI thread by DI resolution.
        _tray.Initialize();
        LogStep(_logger, "tray", sw.ElapsedMilliseconds);
        _overlay.Initialize();
        LogStep(_logger, "overlay", sw.ElapsedMilliseconds);
        StartClipboardHistory();
        _focusNotifier.Start();
        StartWatchFolders();
        LogStep(_logger, "clipboard", sw.ElapsedMilliseconds);

        _trayViewModel.OpenSettingsRequested += (_, _) => OpenSettings();
        _trayViewModel.ExitRequested += (_, _) => Exit();
        _trayViewModel.PauseChanged += (_, paused) => SetPaused(paused);
        _trayViewModel.ClearClipboardRequested += (_, _) => ClearClipboardHistory();
        _settingsViewModel.ClearClipboardRequested += (_, _) => ClearClipboardHistory();
        _trayViewModel.ShowTourRequested += (_, _) => ShowTour();
        _settingsViewModel.ShowTourRequested += (_, _) => ShowTour();
        _hotkeys.Pressed += (_, e) => OnHotkeyPressed(e);
        _mouseTrigger.Pressed += (_, e) => _overlay.OpenFromMouse(e.Window);
        _mouseTrigger.Released += (_, _) => _overlay.OnMouseTriggerReleased();
        _mouseTrigger.AltRightClicked += (_, e) => _overlay.OpenAtItem(e.X, e.Y, e.Window);
        HotkeyBox.RecordingChanged += (_, recording) => OnHotkeyRecording(recording);
        HotkeyBox.Feedback += (_, message) => _settingsViewModel.ShowHotkeyFeedback(message);

        RegisterHotkeys();
        ApplyMouseTrigger();
        ApplyRunAtLogin(previous: null);
        _appliedSettings = _config.Settings;
        LogStarted(_logger);
        ShowTourOnFirstRun();
    }

    /// <summary>Handles a command sent by a second instance.</summary>
    /// <param name="command">Command text.</param>
    public void HandleCommand(string command)
    {
        if (command == "open-settings")
        {
            OpenSettings();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _hotkeys.UnregisterAll();
        _clipboardHistory.Dispose();
        _focusNotifier.Dispose();
        _watchFolders.Dispose();
        _mouseTrigger.Uninstall();
        _tray.Dispose();
    }

    /// <summary>Reads the hotkeys from settings. settings.json is validated on load; the ring default is a last-resort guard.</summary>
    private static DesiredHotkeys ReadHotkeys(AppSettings settings) => new(
        HotkeyGesture.TryParse(settings.Hotkey, out var ring) ? ring : HotkeyGesture.Default,
        HotkeyGesture.TryParse(settings.ClipboardHotkey, out var clipboard) ? clipboard : null,
        HotkeyGesture.TryParse(settings.CaptureHotkey, out var capture) ? capture : null);

    private void RegisterHotkeys()
    {
        var desired = ReadHotkeys(_config.Settings);
        _desiredHotkeys = desired;

        var ringOk = _hotkeys.TryRegister(HotkeyNames.Ring, desired.Ring);
        var taken = new List<string>();
        if (!ringOk)
        {
            taken.Add(desired.Ring.ToString());
        }

        // The optional hotkeys: "" in settings.json turns them off.
        foreach (var (name, gesture) in new[] { (HotkeyNames.Clipboard, desired.Clipboard), (HotkeyNames.Capture, desired.Capture) })
        {
            if (gesture is null)
            {
                _hotkeys.Unregister(name);
            }
            else if (!_hotkeys.TryRegister(name, gesture))
            {
                taken.Add(gesture.ToString());
            }
        }

        if (taken.Count > 0)
        {
            _tray.ShowWarning("HaloDesk hotkey unavailable", $"{string.Join(" and ", taken)} is already used by another app. Choose another hotkey in settings.json.");
            if (!ringOk)
            {
                OpenSettings();
            }
        }
    }

    /// <summary>Pauses the global hotkeys while a hotkey box in Settings records, so pressing one of them is recorded, not run.</summary>
    private void OnHotkeyRecording(bool recording)
    {
        _recordingHotkey = recording;
        if (!_trayViewModel.IsPaused)
        {
            if (recording)
            {
                _hotkeys.UnregisterAll();
            }
            else
            {
                RegisterHotkeys();
            }
        }

        if (!recording)
        {
            _settingsViewModel.ShowHotkeyFeedback(null);
        }
    }

    private void OnHotkeyPressed(HotkeyPressedEventArgs e)
    {
        if (e.Name == HotkeyNames.Capture)
        {
            _overlay.RunDirect("capture.region");
        }
        else
        {
            _overlay.Toggle(e);
        }
    }

    private void OnSettingsChanged()
    {
        var desired = ReadHotkeys(_config.Settings);
        var changed = _desiredHotkeys != desired;
        if (changed && !_trayViewModel.IsPaused && !_recordingHotkey)
        {
            RegisterHotkeys();
        }

        ApplyMouseTrigger();
        ApplyRunAtLogin(_appliedSettings);
        _appliedSettings = _config.Settings;
        _settingsViewModel.OnExternalSettingsChanged();
        _settingsWindow?.ApplyTheme(_config.Settings);

        _toast.Show(changed ? $"Settings reloaded. Hotkey: {desired.Ring}" : "Settings reloaded", ToastKind.Success);
    }

    /// <summary>Installs the middle-button hook when <c>mouseTrigger</c> is <c>Middle</c> and HaloDesk is not paused; removes it otherwise.</summary>
    private void ApplyMouseTrigger()
    {
        var settings = _config.Settings;
        _mouseTrigger.MiddleButton = settings.MouseTrigger == MouseTriggers.Middle;
        _mouseTrigger.AltRightClick = AltRightClicks.Parse(settings.AltRightClick);
        var wanted = !_trayViewModel.IsPaused && (_mouseTrigger.MiddleButton || _mouseTrigger.AltRightClick != AltRightClickMode.Off);
        if (wanted && !_mouseTrigger.IsRunning && !_mouseTrigger.Install())
        {
            _tray.ShowWarning("HaloDesk mouse trigger unavailable", "Windows did not allow the mouse hook. Use the hotkey instead.");
        }
        else if (!wanted && _mouseTrigger.IsRunning)
        {
            _mouseTrigger.Uninstall();
        }
    }

    /// <summary>
    /// Keeps the Run key in step with <c>runAtLogin</c>. It is only written when the setting changes, or at startup to refresh the
    /// path when the setting is on; a Run entry made outside HaloDesk is left alone while the setting stays off.
    /// </summary>
    private void ApplyRunAtLogin(AppSettings? previous)
    {
        var wanted = _config.Settings.RunAtLogin;
        if (previous is not null && previous.RunAtLogin == wanted)
        {
            return;
        }

        if (previous is null && !wanted)
        {
            return;
        }

        try
        {
            if (_startup.IsEnabled != wanted)
            {
                _startup.SetEnabled(wanted);
                LogRunAtLogin(_logger, wanted);
            }
        }
#pragma warning disable CA1031 // The registry is best effort; report and continue.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogRunAtLoginFailed(_logger, ex);
            _toast.Show("Could not change \"Run at login\". See the log for details.", ToastKind.Error);
        }
    }

    private sealed record DesiredHotkeys(HotkeyGesture Ring, HotkeyGesture? Clipboard, HotkeyGesture? Capture);

    private void StartWatchFolders()
    {
        try
        {
            _watchFolders.Start();
        }
#pragma warning disable CA1031 // Watch folders are optional: the ring keeps working without them.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogWatchFoldersFailed(_logger, ex);
            _toast.Show("Watch folders are unavailable. See the log for details.", ToastKind.Error);
        }
    }

    private void StartClipboardHistory()
    {
        try
        {
            _clipboardHistory.Start();
        }
#pragma warning disable CA1031 // History is optional: the ring and transforms keep working without it.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogClipboardFailed(_logger, ex);
            _toast.Show("Clipboard history is unavailable. See the log for details.", ToastKind.Error);
        }
    }

    private async void ClearClipboardHistory()
    {
        try
        {
            if (!await _confirmation.ConfirmAsync(new ConfirmationPrompt("Clear clipboard history?", "Pinned items are kept.")).ConfigureAwait(true))
            {
                return;
            }

            var deleted = _clipboardHistory.Clear();
            _toast.Show(deleted == 1 ? "Cleared 1 clipboard item" : $"Cleared {deleted} clipboard items", ToastKind.Success);
        }
#pragma warning disable CA1031 // Report and continue.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogClipboardFailed(_logger, ex);
            _toast.Show("Could not clear the clipboard history.", ToastKind.Error);
        }
    }

    private void OnConfigError(ConfigError error) => _toast.Show($"{error} Using the last good version.", ToastKind.Error);

    private void SetPaused(bool paused)
    {
        if (paused)
        {
            _hotkeys.UnregisterAll();
            _tray.SetToolTip("HaloDesk (paused)");
        }
        else
        {
            if (!_recordingHotkey)
            {
                RegisterHotkeys();
            }

            _tray.SetToolTip("HaloDesk");
        }

        ApplyMouseTrigger();

        LogPaused(_logger, paused);
    }

    private void OpenSettings()
    {
        _settingsViewModel.Refresh();
        if (_settingsWindow is null)
        {
            _settingsWindow = CreateSettingsWindow();
            PlaceOnCursorMonitor(_settingsWindow);
        }

        _settingsWindow.Show();
        if (_settingsWindow.WindowState == WindowState.Minimized)
        {
            _settingsWindow.WindowState = WindowState.Normal;
        }

        _settingsWindow.Activate();
    }

    private SettingsWindow CreateSettingsWindow()
    {
        var window = new SettingsWindow(_settingsViewModel);
        window.ApplyTheme(_config.Settings);
        window.Closed += (_, _) =>
        {
            _settingsWindow = null;
            _idle.Schedule();
        };
        return window;
    }

    /// <summary>
    /// Centers a new window on the monitor under the cursor, in physical pixels and capped to its work area.
    /// <c>CenterScreen</c> uses the primary monitor's DPI and can leave the window half off a monitor with a different scale.
    /// </summary>
    private void PlaceOnCursorMonitor(Window window)
    {
        var (workArea, dpi) = _capture.GetMonitor(_capture.GetCursorPosition());
        var width = Math.Min(Core.Geometry.OverlayPlacement.DipsToPixels(window.Width, dpi), workArea.Width);
        var height = Math.Min(Core.Geometry.OverlayPlacement.DipsToPixels(window.Height, dpi), workArea.Height);
        var bounds = new Core.Geometry.Rect(
            workArea.Left + ((workArea.Width - width) / 2),
            workArea.Top + ((workArea.Height - height) / 2),
            width,
            height);

        var handle = new WindowInteropHelper(window).EnsureHandle();
        WindowInterop.Move(handle, bounds); // Move, not SetBounds: these are ordinary windows and must not stay on top.
        window.ContentRendered += (_, _) => WindowInterop.Move(handle, bounds); // Re-apply after the first DPI change.
    }

    private void ShowTourOnFirstRun()
    {
        if (File.Exists(AppPaths.TourShownMarker))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.TourShownMarker)!);
            File.WriteAllText(AppPaths.TourShownMarker, DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (IOException ex)
        {
            LogTourMarkerFailed(_logger, ex); // The tour then shows again next time; nothing else depends on it.
        }

        Application.Current.Dispatcher.BeginInvoke(ShowTour, DispatcherPriority.ApplicationIdle);
    }

    private void ShowTour()
    {
        if (_tourWindow is not null)
        {
            _tourWindow.Activate();
            return;
        }

        var viewModel = new TourViewModel(_config.Settings, _config.Rings);
        var window = new TourWindow(viewModel, _config.Settings);
        viewModel.Finished += (_, openSettings) =>
        {
            window.Close();
            if (openSettings)
            {
                OpenSettings();
            }
        };
        window.Closed += (_, _) =>
        {
            _tourWindow = null;
            _idle.Schedule();
        };
        _tourWindow = window;
        PlaceOnCursorMonitor(window);
        window.Show();
        window.Activate();
    }

    private void Exit()
    {
        Dispose();
        _lifetime.StopApplication();
        Application.Current.Shutdown();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Shell start: {Step} ready after {ElapsedMs} ms")]
    private static partial void LogStep(ILogger logger, string step, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the tour marker")]
    private static partial void LogTourMarkerFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Shell started")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Clipboard history failed")]
    private static partial void LogClipboardFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Watch folders failed to start")]
    private static partial void LogWatchFoldersFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Run at login: {Enabled}")]
    private static partial void LogRunAtLogin(ILogger logger, bool enabled);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Changing the Run key failed")]
    private static partial void LogRunAtLoginFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Paused: {Paused}")]
    private static partial void LogPaused(ILogger logger, bool paused);
}
