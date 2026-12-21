using HaloDesk.Core.Presets;
using HaloDesk.Core.Rings;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Core.Config;

/// <summary>
/// File-backed <see cref="IConfigStore"/>. Missing files are created from the commented built-in defaults. Changes are picked
/// up by a debounced <see cref="FileSystemWatcher"/>; a file that fails to parse keeps the last good config.
/// </summary>
public sealed partial class ConfigStore : IConfigStore, IDisposable
{
    private const int ReadAttempts = 5;

    /// <summary>How many backups of each file are kept.</summary>
    private const int BackupsKept = 10;

    private const string RingsHeader =
        "// HaloDesk rings, saved by the Settings window. The previous version of this file is in the \"backups\" folder.\n" +
        "// You can still edit this file by hand; saving applies the change immediately. Reference: docs/config-schema.md.\n";

    private const string SettingsHeader =
        "// HaloDesk settings, saved by the Settings window. The previous version of this file is in the \"backups\" folder.\n" +
        "// Reference: docs/config-schema.md in the HaloDesk repository.\n";

    private const string PresetsHeader =
        "// HaloDesk conversion presets and watch folders, saved by the Settings window. The previous version of this file is in\n" +
        "// the \"backups\" folder. Tokens for \"fileName\": {name} {preset} {format} {date}. Reference: docs/config-schema.md.\n";

    private readonly ILogger<ConfigStore> _logger;
    private readonly TimeSpan _debounce;
    private readonly object _gate = new();
    private readonly Dictionary<string, Timer> _pending = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? _watcher;
    private RingsDocument _rings;
    private AppSettings _settings = AppSettings.Default;
    private PresetsDocument _presets = new();
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="ConfigStore"/> class.</summary>
    /// <param name="directory">Folder holding <c>rings.json</c> and <c>settings.json</c>.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="debounce">Delay after the last change before reloading; editors often write a file several times.</param>
    public ConfigStore(string directory, ILogger<ConfigStore> logger, TimeSpan? debounce = null)
    {
        Directory = directory;
        _logger = logger;
        _debounce = debounce ?? TimeSpan.FromMilliseconds(300);
        _rings = DefaultConfig.Rings;
    }

    /// <inheritdoc />
    public event EventHandler? RingsChanged;

    /// <inheritdoc />
    public event EventHandler? SettingsChanged;

    /// <inheritdoc />
    public event EventHandler? PresetsChanged;

    /// <inheritdoc />
    public event EventHandler<ConfigError>? LoadFailed;

    /// <inheritdoc />
    public string Directory { get; }

    /// <inheritdoc />
    public RingsDocument Rings => Volatile.Read(ref _rings);

    /// <inheritdoc />
    public AppSettings Settings => Volatile.Read(ref _settings);

    /// <inheritdoc />
    public PresetsDocument Presets => Volatile.Read(ref _presets);

    /// <inheritdoc />
    public string BackupDirectory => Path.Combine(Directory, "backups");

    private string RingsPath => Path.Combine(Directory, ConfigParser.RingsFileName);

    private string SettingsPath => Path.Combine(Directory, ConfigParser.SettingsFileName);

    private string PresetsPath => Path.Combine(Directory, PresetsParser.FileName);

    /// <inheritdoc />
    public void Initialize()
    {
        System.IO.Directory.CreateDirectory(Directory);
        WriteIfMissing(ConfigParser.RingsFileName, DefaultConfig.RingsJson);
        UpgradeUntouchedDefault(ConfigParser.RingsFileName, DefaultConfig.RingsJson, DefaultConfig.PreviousRingsSha256);
        WriteIfMissing(ConfigParser.SettingsFileName, DefaultConfig.SettingsJson);
        WriteIfMissing(PresetsParser.FileName, DefaultConfig.PresetsJson);

        ReloadRings(raiseChanged: false);
        ReloadSettings(raiseChanged: false);
        ReloadPresets(raiseChanged: false);

        _watcher = new FileSystemWatcher(Directory, "*.json")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            IncludeSubdirectories = false,
        };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
        _watcher.EnableRaisingEvents = true;
    }

    /// <inheritdoc />
    public ConfigResult<RingsDocument> SaveRings(RingsDocument rings)
    {
        ArgumentNullException.ThrowIfNull(rings);
        var errors = ConfigParser.Validate(rings);
        if (errors.Count > 0)
        {
            return new ConfigResult<RingsDocument>(null, errors);
        }

        var json = RingsHeader + ConfigParser.SerializeRings(rings) + Environment.NewLine;

        // What is written must load back exactly; never replace a working file with one that would not.
        var check = ConfigParser.ParseRings(json);
        if (!check.IsSuccess)
        {
            return check;
        }

        if (Write(RingsPath, json) is { } error)
        {
            return ConfigResult.Fail<RingsDocument>(error);
        }

        Volatile.Write(ref _rings, check.Value!);
        return check;
    }

    /// <inheritdoc />
    public ConfigResult<AppSettings> SaveSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = ConfigParser.ValidateSettings(settings);
        if (errors.Count > 0)
        {
            return new ConfigResult<AppSettings>(null, errors);
        }

        var json = SettingsHeader + ConfigParser.Serialize(settings) + Environment.NewLine;
        var check = ConfigParser.ParseSettings(json);
        if (!check.IsSuccess)
        {
            return check;
        }

        if (Write(SettingsPath, json) is { } error)
        {
            return ConfigResult.Fail<AppSettings>(error);
        }

        Volatile.Write(ref _settings, check.Value!);
        return check;
    }

    /// <inheritdoc />
    public ConfigResult<PresetsDocument> SavePresets(PresetsDocument presets)
    {
        ArgumentNullException.ThrowIfNull(presets);
        var errors = PresetsParser.Validate(presets);
        if (errors.Count > 0)
        {
            return new ConfigResult<PresetsDocument>(null, errors);
        }

        var json = PresetsHeader + PresetsParser.Serialize(presets) + Environment.NewLine;
        var check = PresetsParser.Parse(json);
        if (!check.IsSuccess)
        {
            return check;
        }

        if (Write(PresetsPath, json) is { } error)
        {
            return ConfigResult.Fail<PresetsDocument>(error);
        }

        Volatile.Write(ref _presets, check.Value!);
        return check;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var timer in _pending.Values)
            {
                timer.Dispose();
            }

            _pending.Clear();
        }

        _watcher?.Dispose();
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        var name = Path.GetFileName(e.FullPath);
        if (!name.Equals(ConfigParser.RingsFileName, StringComparison.OrdinalIgnoreCase)
            && !name.Equals(ConfigParser.SettingsFileName, StringComparison.OrdinalIgnoreCase)
            && !name.Equals(PresetsParser.FileName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_pending.TryGetValue(name, out var timer))
            {
                timer.Change(_debounce, Timeout.InfiniteTimeSpan);
            }
            else
            {
                _pending[name] = new Timer(OnDebounced, name, _debounce, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void OnDebounced(object? state)
    {
        var name = (string)state!;
        lock (_gate)
        {
            if (_pending.Remove(name, out var timer))
            {
                timer.Dispose();
            }

            if (_disposed)
            {
                return;
            }
        }

        try
        {
            if (name.Equals(ConfigParser.RingsFileName, StringComparison.OrdinalIgnoreCase))
            {
                ReloadRings(raiseChanged: true);
            }
            else if (name.Equals(PresetsParser.FileName, StringComparison.OrdinalIgnoreCase))
            {
                ReloadPresets(raiseChanged: true);
            }
            else
            {
                ReloadSettings(raiseChanged: true);
            }
        }
#pragma warning disable CA1031 // A reload failure must never take down the watcher thread.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogReloadCrashed(_logger, ex, name);
        }
    }

    private void ReloadRings(bool raiseChanged)
    {
        var result = Read(RingsPath, ConfigParser.RingsFileName) is { } json
            ? ConfigParser.ParseRings(json)
            : ConfigResult.Fail<RingsDocument>(new ConfigError(ConfigParser.RingsFileName, "The file could not be read."));
        if (!result.IsSuccess)
        {
            Report(result.Errors);
            return;
        }

        Volatile.Write(ref _rings, result.Value!);
        LogLoaded(_logger, ConfigParser.RingsFileName);
        if (raiseChanged)
        {
            RingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ReloadSettings(bool raiseChanged)
    {
        var result = Read(SettingsPath, ConfigParser.SettingsFileName) is { } json
            ? ConfigParser.ParseSettings(json)
            : ConfigResult.Fail<AppSettings>(new ConfigError(ConfigParser.SettingsFileName, "The file could not be read."));
        if (!result.IsSuccess)
        {
            Report(result.Errors);
            return;
        }

        Volatile.Write(ref _settings, result.Value!);
        LogLoaded(_logger, ConfigParser.SettingsFileName);
        if (raiseChanged)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ReloadPresets(bool raiseChanged)
    {
        var result = Read(PresetsPath, PresetsParser.FileName) is { } json
            ? PresetsParser.Parse(json)
            : ConfigResult.Fail<PresetsDocument>(new ConfigError(PresetsParser.FileName, "The file could not be read."));
        if (!result.IsSuccess)
        {
            Report(result.Errors);
            return;
        }

        Volatile.Write(ref _presets, result.Value!);
        LogLoaded(_logger, PresetsParser.FileName);
        if (raiseChanged)
        {
            PresetsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Report(IReadOnlyList<ConfigError> errors)
    {
        foreach (var error in errors)
        {
            LogInvalid(_logger, error);
        }

        LoadFailed?.Invoke(this, errors[0]);
    }

    private string? Read(string path, string name)
    {
        // Editors may still hold the file open right after the change notification.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (IOException ex) when (attempt < ReadAttempts && ex is not FileNotFoundException and not DirectoryNotFoundException)
            {
                Thread.Sleep(50 * attempt);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogReadFailed(_logger, ex, name);
                return null;
            }
        }
    }

    /// <summary>
    /// Keeps a timestamped copy of the current file in <see cref="BackupDirectory"/> (the newest <see cref="BackupsKept"/> per file),
    /// then replaces it atomically: the new text goes to a temporary file that is renamed over the old one.
    /// </summary>
    private ConfigError? Write(string path, string contents)
    {
        var name = Path.GetFileName(path);
        var temp = path + ".saving";
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            if (File.Exists(path))
            {
                System.IO.Directory.CreateDirectory(BackupDirectory);
                var stem = Path.GetFileNameWithoutExtension(path);
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);
                File.Copy(path, Path.Combine(BackupDirectory, $"{stem}-{stamp}.json"), overwrite: true);
                PruneBackups(stem);
            }

            File.WriteAllText(temp, contents);
            File.Move(temp, path, overwrite: true);
            LogSaved(_logger, name);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSaveFailed(_logger, ex, name);
            try
            {
                File.Delete(temp);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // Best effort.
            }

            return new ConfigError(name, $"Could not save the file: {ex.Message}");
        }
    }

    private void PruneBackups(string stem)
    {
        var old = new DirectoryInfo(BackupDirectory).GetFiles(stem + "-*.json")
            .OrderByDescending(f => f.Name, StringComparer.Ordinal)
            .Skip(BackupsKept);
        foreach (var file in old)
        {
            file.Delete();
        }
    }

    private void WriteIfMissing(string fileName, string contents)
    {
        var path = Path.Combine(Directory, fileName);
        if (File.Exists(path))
        {
            return;
        }

        File.WriteAllText(path, contents);
        LogDefaultWritten(_logger, fileName);
    }

    /// <summary>
    /// Replaces a config file that is byte-for-byte an older shipped default (ignoring line endings) with the current default,
    /// so new built-in rings reach users who never edited the file. Edited files are never touched.
    /// </summary>
    private void UpgradeUntouchedDefault(string fileName, string contents, IReadOnlyCollection<string> previousSha256)
    {
        var path = Path.Combine(Directory, fileName);
        try
        {
            var current = DefaultConfig.Sha256(File.ReadAllText(path));
            if (previousSha256.Contains(current, StringComparer.OrdinalIgnoreCase))
            {
                File.WriteAllText(path, contents);
                LogDefaultUpgraded(_logger, fileName);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogReadFailed(_logger, ex, fileName);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Updated the unedited default {File} to the current version")]
    private static partial void LogDefaultUpgraded(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Information, Message = "Saved {File} from the Settings window")]
    private static partial void LogSaved(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save {File}")]
    private static partial void LogSaveFailed(ILogger logger, Exception ex, string file);

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {File}")]
    private static partial void LogLoaded(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Information, Message = "Wrote default {File}")]
    private static partial void LogDefaultWritten(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Config error, keeping the last good config: {Error}")]
    private static partial void LogInvalid(ILogger logger, ConfigError error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read {File}")]
    private static partial void LogReadFailed(ILogger logger, Exception ex, string file);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reloading {File} failed")]
    private static partial void LogReloadCrashed(ILogger logger, Exception ex, string file);
}
