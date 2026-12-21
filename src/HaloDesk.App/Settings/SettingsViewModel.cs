using System.Reflection;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.App.Hosting;
using HaloDesk.Core.Config;
using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Hotkeys;

namespace HaloDesk.App.Settings;

/// <summary>
/// The Settings window's General, Clipboard and Integrations pages. Every change is checked with the same rules as loading
/// <c>settings.json</c> and saved half a second after the last edit (the previous file goes to the backups folder).
/// </summary>
internal sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    private readonly IHotkeyService _hotkeys;
    private readonly IProcessLauncher _launcher;
    private readonly IConfigStore _config;
    private readonly ISecretStore _secrets;
    private readonly DispatcherTimer _saveTimer;
    private bool _loading;

    [ObservableProperty]
    private string _hotkeyStatus = string.Empty;

    [ObservableProperty]
    private string _hotkey = string.Empty;

    [ObservableProperty]
    private string _clipboardHotkey = string.Empty;

    [ObservableProperty]
    private string _captureHotkey = string.Empty;

    [ObservableProperty]
    private string _mouseTrigger = MouseTriggers.Off;

    [ObservableProperty]
    private string _altRightClick = AltRightClicks.Off;

    [ObservableProperty]
    private bool _gestureMode;

    [ObservableProperty]
    private string _theme = "System";

    [ObservableProperty]
    private bool _reduceMotion;

    [ObservableProperty]
    private bool _runAtLogin;

    [ObservableProperty]
    private string _captureFolder = string.Empty;

    [ObservableProperty]
    private int _focusMinutes;

    [ObservableProperty]
    private int _breakMinutes;

    [ObservableProperty]
    private bool _focusLog;

    [ObservableProperty]
    private string _projectFolder = string.Empty;

    /// <summary>The <c>projectRoots</c> setting as one line, separated by <c>;</c>.</summary>
    [ObservableProperty]
    private string _projectRoots = string.Empty;

    [ObservableProperty]
    private bool _clipboardHistory;

    [ObservableProperty]
    private int _clipboardHistoryLimit;

    [ObservableProperty]
    private int _clipboardHistoryDays;

    [ObservableProperty]
    private string _newExcludedApp = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FfmpegStatus))]
    private string _ffmpegPath = string.Empty;

    [ObservableProperty]
    private int _jpegQuality;

    [ObservableProperty]
    private string _aiEndpoint = string.Empty;

    [ObservableProperty]
    private string _aiModel = string.Empty;

    [ObservableProperty]
    private string _aiKeyStatus = string.Empty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _saveStatus = string.Empty;

    /// <summary>What the hotkey box being recorded says (empty when none is).</summary>
    [ObservableProperty]
    private string _hotkeyFeedback = string.Empty;

    public SettingsViewModel(IHotkeyService hotkeys, IProcessLauncher launcher, IConfigStore config, ISecretStore secrets, RingEditorViewModel rings, PresetsViewModel presets)
    {
        _hotkeys = hotkeys;
        _launcher = launcher;
        _config = config;
        _secrets = secrets;
        RefreshAiKeyStatus();
        Rings = rings;
        Presets = presets;
        _saveTimer = new DispatcherTimer { Interval = SaveDelay };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Save();
        };
        ExcludedApps.CollectionChanged += (_, _) => ScheduleSave();
    }

    public event EventHandler? ClearClipboardRequested;

    /// <summary>Raised by "Show the tour" on the About page.</summary>
    public event EventHandler? ShowTourRequested;

    /// <summary>Gets the running version.</summary>
    public string CurrentVersion { get; } =
        typeof(SettingsViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>Gets how this copy runs.</summary>
    public string InstallKind { get; } = StorePackage.IsPackaged ? "Microsoft Store app; the Store keeps it up to date" : "Running from a build folder";

    /// <summary>Gets where the user's data is.</summary>
    public string DataNote { get; } =
        $"Settings and rings: {AppPaths.ConfigDirectory}. Clipboard history, logs and the focus log: {AppPaths.LocalDirectory}. HaloDesk sends none of it anywhere unless you use Ask AI"
        + (StorePackage.IsPackaged ? ". Uninstalling HaloDesk deletes it." : ".");

    /// <summary>Gets the ring editor (Rings page).</summary>
    public RingEditorViewModel Rings { get; }

    /// <summary>Gets the Presets page.</summary>
    public PresetsViewModel Presets { get; }

    /// <summary>Gets the values offered for the mouse trigger.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> MouseTriggerChoices { get; } =
    [
        new(MouseTriggers.Off, "Off"),
        new(MouseTriggers.Middle, "Hold the middle button"),
    ];

    /// <summary>Gets the values offered for Alt+Right-click.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> AltRightClickChoices { get; } =
    [
        new(AltRightClicks.Off, "Off"),
        new(AltRightClicks.Explorer, "Files in Explorer and on the Desktop"),
        new(AltRightClicks.Everywhere, "Everywhere"),
    ];

    /// <summary>Gets the themes.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> ThemeChoices { get; } =
    [
        new("System", "Follow Windows"),
        new("Light", "Light"),
        new("Dark", "Dark"),
    ];

    /// <summary>Gets the apps whose clipboard content is never recorded.</summary>
    public ObservableCollection<string> ExcludedApps { get; } = [];

    public string SettingsPath { get; } = AppPaths.ConfigDirectory;

    public string LogsPath { get; } = AppPaths.LogsDirectory;

    /// <summary>Gets whether ffmpeg was found at the configured path.</summary>
    public string FfmpegStatus
    {
        get
        {
            if (string.IsNullOrWhiteSpace(FfmpegPath))
            {
                return "Not set: the video conversions are greyed out.";
            }

            var path = Environment.ExpandEnvironmentVariables(FfmpegPath.Trim());
            var exe = Directory.Exists(path) ? Path.Combine(path, "ffmpeg.exe") : path;
            return File.Exists(exe) ? $"Found: {exe}" : "Not found at that path.";
        }
    }

    /// <summary>Reloads every field from the current settings and refreshes the hotkey status. Call when the window opens.</summary>
    public void Refresh()
    {
        Load(_config.Settings);
        Rings.Refresh();
        Presets.Refresh();
    }

    /// <summary>Called when settings.json was reloaded (our own save or an edit elsewhere).</summary>
    public void OnExternalSettingsChanged()
    {
        if (!_saveTimer.IsEnabled)
        {
            Load(_config.Settings);
        }
    }

    /// <summary>Shows what a hotkey box reports while it records; when recording ends, drops the prompt and refreshes the active hotkeys.</summary>
    /// <param name="message">Feedback, or <see langword="null"/> when recording ended.</param>
    public void ShowHotkeyFeedback(string? message)
    {
        if (message is not null)
        {
            HotkeyFeedback = message;
            return;
        }

        if (HotkeyFeedback.StartsWith("Recording", StringComparison.Ordinal))
        {
            HotkeyFeedback = string.Empty;
        }

        RefreshHotkeyStatus();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(HotkeyStatus) or nameof(HotkeyFeedback) or nameof(Error) or nameof(SaveStatus) or nameof(NewExcludedApp) or nameof(FfmpegStatus) or nameof(AiKeyStatus)))
        {
            ScheduleSave();
        }
    }

    private void ScheduleSave()
    {
        if (_loading)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
        SaveStatus = "Saving…";
    }

    private void Load(AppSettings s)
    {
        _loading = true;
        try
        {
            Hotkey = s.Hotkey;
            ClipboardHotkey = s.ClipboardHotkey;
            CaptureHotkey = s.CaptureHotkey;
            MouseTrigger = s.MouseTrigger;
            AltRightClick = s.AltRightClick;
            GestureMode = s.GestureMode;
            Theme = s.Theme;
            ReduceMotion = s.ReduceMotion;
            RunAtLogin = s.RunAtLogin;
            CaptureFolder = s.CaptureFolder;
            FocusMinutes = s.FocusMinutes;
            BreakMinutes = s.BreakMinutes;
            FocusLog = s.FocusLog;
            ProjectFolder = s.ProjectFolder;
            if (!SplitRoots(ProjectRoots).SequenceEqual(s.ProjectRoots, StringComparer.OrdinalIgnoreCase))
            {
                ProjectRoots = string.Join("; ", s.ProjectRoots);
            }

            ClipboardHistory = s.ClipboardHistory;
            ClipboardHistoryLimit = s.ClipboardHistoryLimit;
            ClipboardHistoryDays = s.ClipboardHistoryDays;
            FfmpegPath = s.FfmpegPath;
            JpegQuality = s.JpegQuality;
            AiEndpoint = s.AiEndpoint;
            AiModel = s.AiModel;
            if (!ExcludedApps.SequenceEqual(s.ClipboardExcludedApps))
            {
                ExcludedApps.Clear();
                foreach (var app in s.ClipboardExcludedApps)
                {
                    ExcludedApps.Add(app);
                }
            }

            Error = null;
            RefreshHotkeyStatus();
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>The settings as shown; fields the window does not edit keep their current values.</summary>
    private AppSettings Build() => _config.Settings with
    {
        Hotkey = Hotkey.Trim(),
        ClipboardHotkey = ClipboardHotkey.Trim(),
        CaptureHotkey = CaptureHotkey.Trim(),
        MouseTrigger = MouseTrigger,
        AltRightClick = AltRightClick,
        GestureMode = GestureMode,
        Theme = Theme,
        ReduceMotion = ReduceMotion,
        RunAtLogin = RunAtLogin,
        CaptureFolder = CaptureFolder.Trim(),
        FocusMinutes = FocusMinutes,
        BreakMinutes = BreakMinutes,
        FocusLog = FocusLog,
        ProjectFolder = ProjectFolder.Trim(),
        ProjectRoots = SplitRoots(ProjectRoots),
        ClipboardHistory = ClipboardHistory,
        ClipboardHistoryLimit = ClipboardHistoryLimit,
        ClipboardHistoryDays = ClipboardHistoryDays,
        ClipboardExcludedApps = [.. ExcludedApps],
        FfmpegPath = FfmpegPath.Trim(),
        JpegQuality = JpegQuality,
        AiEndpoint = AiEndpoint.Trim(),
        AiModel = AiModel.Trim(),
    };

    private void Save()
    {
        var result = _config.SaveSettings(Build());
        if (result.IsSuccess)
        {
            Error = null;
            SaveStatus = "Saved";
        }
        else
        {
            // Inline message; nothing is written until it is fixed.
            Error = result.Errors[0].Message;
            SaveStatus = "Not saved";
        }
    }

    /// <summary>Stores the Ask AI key with DPAPI (never in settings.json), or removes it when empty.</summary>
    /// <param name="key">The key as typed.</param>
    public void SaveAiKey(string key)
    {
        try
        {
            _secrets.Write(Actions.Ai.AskAiAction.KeyName, key.Trim());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AiKeyStatus = "Could not save the key.";
            return;
        }

        RefreshAiKeyStatus();
    }

    private void RefreshAiKeyStatus() =>
        AiKeyStatus = string.IsNullOrEmpty(_secrets.Read(Actions.Ai.AskAiAction.KeyName))
            ? "No key saved."
            : "A key is saved (encrypted for your Windows account).";

    private void RefreshHotkeyStatus()
    {
        var ring = _hotkeys.GetRegistered(HotkeyNames.Ring);
        HotkeyStatus = ring is null
            ? "The ring hotkey is not registered: another app may be using it, or HaloDesk is paused."
            : string.Join(
                "    ",
                new[]
                {
                    $"Active: ring {ring}",
                    _hotkeys.GetRegistered(HotkeyNames.Clipboard) is { } clipboard ? $"clipboard {clipboard}" : null,
                    _hotkeys.GetRegistered(HotkeyNames.Capture) is { } capture ? $"screenshot {capture}" : null,
                }.Where(s => s is not null));
    }

    /// <summary>Adds a folder to the project roots (the Add… button).</summary>
    /// <param name="folder">Full folder path.</param>
    public void AddProjectRoot(string folder)
    {
        var roots = SplitRoots(ProjectRoots);
        if (!roots.Contains(folder, StringComparer.OrdinalIgnoreCase))
        {
            ProjectRoots = string.Join("; ", [.. roots, folder]);
        }
    }

    private static string[] SplitRoots(string text) =>
        [.. text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase)];

    [RelayCommand]
    private void AddExcludedApp()
    {
        var name = Path.GetFileNameWithoutExtension(NewExcludedApp.Trim());
        if (name.Length > 0 && !ExcludedApps.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            ExcludedApps.Add(name);
        }

        NewExcludedApp = string.Empty;
    }

    [RelayCommand]
    private void RemoveExcludedApp(string? name)
    {
        if (name is not null)
        {
            ExcludedApps.Remove(name);
        }
    }

    [RelayCommand]
    private void ShowTour() => ShowTourRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenGuide()
    {
        var guide = Path.Combine(AppContext.BaseDirectory, "docs", "HaloDesk guide.md");
        if (File.Exists(guide))
        {
            _launcher.Start(new ProcessLaunchRequest(guide, []));
        }
    }

    [RelayCommand]
    private void ClearClipboard() => ClearClipboardRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenLogsFolder() => OpenFolder(AppPaths.LogsDirectory);

    [RelayCommand]
    private void OpenConfigFolder() => OpenFolder(AppPaths.ConfigDirectory);

    [RelayCommand]
    private void OpenBackupsFolder() => OpenFolder(_config.BackupDirectory);

    private void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        _launcher.Start(new ProcessLaunchRequest(path, []));
    }
}
