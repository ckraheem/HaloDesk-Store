using HaloDesk.Core.Presets;
using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Config;

/// <summary>Holds the last good <c>rings.json</c>, <c>settings.json</c> and <c>presets.json</c> and reloads them when the files change.</summary>
public interface IConfigStore
{
    /// <summary>Raised (on a thread-pool thread) after <c>rings.json</c> was reloaded successfully.</summary>
    event EventHandler? RingsChanged;

    /// <summary>Raised (on a thread-pool thread) after <c>settings.json</c> was reloaded successfully.</summary>
    event EventHandler? SettingsChanged;

    /// <summary>Raised (on a thread-pool thread) after <c>presets.json</c> was reloaded successfully.</summary>
    event EventHandler? PresetsChanged;

    /// <summary>Raised (on a thread-pool thread) when a file could not be loaded; the previous config stays active.</summary>
    event EventHandler<ConfigError>? LoadFailed;

    /// <summary>Gets the folder that holds the config files.</summary>
    string Directory { get; }

    /// <summary>Gets the last good rings.</summary>
    RingsDocument Rings { get; }

    /// <summary>Gets the last good settings.</summary>
    AppSettings Settings { get; }

    /// <summary>Gets the last good conversion presets and watch folders.</summary>
    PresetsDocument Presets { get; }

    /// <summary>Gets the folder where the previous version of a file is kept each time it is saved from the Settings window.</summary>
    string BackupDirectory { get; }

    /// <summary>Writes default files that are missing, loads both files and starts watching for changes.</summary>
    void Initialize();

    /// <summary>
    /// Validates and saves <c>rings.json</c> (from the ring editor), backing up the previous file first. The new rings apply
    /// immediately; <see cref="RingsChanged"/> follows when the file watcher sees the write.
    /// </summary>
    /// <param name="rings">The rings.</param>
    /// <returns>The saved rings, or the validation or I/O errors (nothing is written then).</returns>
    ConfigResult<RingsDocument> SaveRings(RingsDocument rings);

    /// <summary>Validates and saves <c>settings.json</c>, backing up the previous file first.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The saved settings, or the errors (nothing is written then).</returns>
    ConfigResult<AppSettings> SaveSettings(AppSettings settings);

    /// <summary>Validates and saves <c>presets.json</c>, backing up the previous file first. The presets apply immediately.</summary>
    /// <param name="presets">Presets and watch folders.</param>
    /// <returns>The saved presets, or the errors (nothing is written then).</returns>
    ConfigResult<PresetsDocument> SavePresets(PresetsDocument presets);
}
