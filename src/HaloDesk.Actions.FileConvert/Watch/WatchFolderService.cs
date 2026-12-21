using System.Collections.Concurrent;
using System.Globalization;
using HaloDesk.Actions.FileConvert.Images;
using HaloDesk.Core.Config;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Presets;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.FileConvert.Watch;

/// <summary>
/// Converts images that land in the watch folders of <c>presets.json</c>. Only files directly in a folder count; outputs go to
/// the preset's folder or a <c>converted</c> subfolder, so they are never converted again. A file is converted once it has
/// stopped changing and can be opened exclusively (a copy or download has finished). With <c>moveOriginalsTo</c> the original
/// moves into that subfolder afterwards, which also makes it safe to convert files that arrived while HaloDesk was not running.
/// </summary>
public sealed partial class WatchFolderService : IDisposable
{
    /// <summary>Where outputs go when the preset sets no output folder.</summary>
    public const string ConvertedSubfolder = "converted";

    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ReportDelay = TimeSpan.FromSeconds(1.5);

    private readonly IConfigStore _config;
    private readonly PresetConverter _converter;
    private readonly IToastService _toast;
    private readonly ILogger<WatchFolderService> _logger;
    private readonly TimeSpan _settle;
    private readonly object _gate = new();
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly ConcurrentDictionary<string, Timer> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _working = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private readonly Timer _reportTimer;
    private int _converted;
    private int _failed;
    private string? _lastError;
    private bool _started;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="WatchFolderService"/> class.</summary>
    /// <param name="config">Presets and watch folders.</param>
    /// <param name="converter">Applies a preset.</param>
    /// <param name="toast">Reports results.</param>
    /// <param name="logger">Logger (file names only at Debug level).</param>
    /// <param name="settle">How long a file must stay unchanged before it is converted (default 1 second).</param>
    public WatchFolderService(IConfigStore config, PresetConverter converter, IToastService toast, ILogger<WatchFolderService> logger, TimeSpan? settle = null)
    {
        _config = config;
        _converter = converter;
        _toast = toast;
        _logger = logger;
        _settle = settle ?? TimeSpan.FromSeconds(1);
        _reportTimer = new Timer(_ => Report(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Raised after each file was converted (output path), for tests and diagnostics.</summary>
    public event EventHandler<string>? Converted;

    /// <summary>Gets the folders being watched now (full paths).</summary>
    public IReadOnlyList<string> ActiveFolders
    {
        get
        {
            lock (_gate)
            {
                return _watchers.Select(w => w.Path).ToList();
            }
        }
    }

    /// <summary>Starts watching and follows later changes to <c>presets.json</c>.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _config.PresetsChanged += OnPresetsChanged;
        Apply();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _config.PresetsChanged -= OnPresetsChanged;
            StopWatchers();
        }

        _stop.Cancel();
        foreach (var timer in _pending.Values)
        {
            timer.Dispose();
        }

        _pending.Clear();
        _reportTimer.Dispose();
        _stop.Dispose();
    }

    private void OnPresetsChanged(object? sender, EventArgs e) => Apply();

    /// <summary>Replaces the watchers with one per watch folder that is not paused.</summary>
    private void Apply()
    {
        var backlog = new List<(string File, WatchFolder Folder)>();
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            StopWatchers();
            foreach (var folder in _config.Presets.WatchFolders.Where(f => !f.Paused))
            {
                var path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Folder.Trim()));
                if (!Directory.Exists(path))
                {
                    LogMissingFolder(_logger);
                    _toast.Show($"Watch folder not found: {path}", ToastKind.Error);
                    continue;
                }

                try
                {
                    var watcher = new FileSystemWatcher(path)
                    {
                        IncludeSubdirectories = false,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                        InternalBufferSize = 64 * 1024,
                    };
                    watcher.Created += (_, e) => Queue(e.FullPath, folder);
                    watcher.Changed += (_, e) => Queue(e.FullPath, folder);
                    watcher.Renamed += (_, e) => Queue(e.FullPath, folder);
                    watcher.Error += (_, e) => LogWatcherError(_logger, e.GetException());
                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
                {
                    LogWatcherError(_logger, ex);
                    _toast.Show($"Cannot watch {path}: {ex.Message}", ToastKind.Error);
                    continue;
                }

                // Moved originals mean anything still here has not been converted yet, e.g. it arrived while HaloDesk was off.
                if (!string.IsNullOrWhiteSpace(folder.MoveOriginalsTo))
                {
                    backlog.AddRange(SafeFiles(path).Select(f => (f, folder)));
                }
            }

            LogWatching(_logger, _watchers.Count);
        }

        foreach (var (file, folder) in backlog)
        {
            Queue(file, folder);
        }
    }

    private void StopWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    /// <summary>(Re)starts the settle timer of a file; it is converted once no event arrived for the settle time.</summary>
    private void Queue(string file, WatchFolder folder)
    {
        if (_stop.IsCancellationRequested || !PresetConverter.CanConvert(file) || _working.ContainsKey(file))
        {
            return;
        }

        var timer = _pending.GetOrAdd(file, f => new Timer(_ => _ = ProcessAsync(f, folder), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));
        try
        {
            timer.Change(_settle, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // Stopped meanwhile.
        }
    }

    private async Task ProcessAsync(string file, WatchFolder folder)
    {
        if (_pending.TryRemove(file, out var timer))
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        if (!_working.TryAdd(file, 0))
        {
            return;
        }

        try
        {
            if (!await WaitUntilReadyAsync(file, _stop.Token).ConfigureAwait(false))
            {
                return; // Gone (moved, deleted) or never finished writing.
            }

            var preset = _config.Presets.Find(folder.Preset)
                ?? throw new InvalidOperationException($"there is no preset named \"{folder.Preset}\"");
            var output = await _converter.ConvertAsync(file, preset, ConvertedSubfolder, _stop.Token).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(folder.MoveOriginalsTo))
            {
                MoveOriginal(file, folder.MoveOriginalsTo.Trim());
            }

            var name = Path.GetFileName(file);
            LogConverted(_logger, name);
            Interlocked.Increment(ref _converted);
            Converted?.Invoke(this, output);
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // Shutting down.
        }
#pragma warning disable CA1031 // A failing file is reported and the watcher keeps going.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailed(_logger, ex);
            Interlocked.Increment(ref _failed);
            _lastError = $"{Path.GetFileName(file)}: {ex.Message}";
        }
        finally
        {
            _working.TryRemove(file, out _);
            ScheduleReport();
        }
    }

    /// <summary>Waits until the file can be opened exclusively (the writer is done); <see langword="false"/> if it disappears or times out.</summary>
    private static async Task<bool> WaitUntilReadyAsync(string file, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + ReadyTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (!File.Exists(file))
            {
                return false;
            }

            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
                if (stream.Length > 0)
                {
                    return true;
                }
            }
            catch (IOException)
            {
                // Still being written.
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            await Task.Delay(500, ct).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>Moves the original into <paramref name="subfolder"/> without overwriting anything there.</summary>
    private static void MoveOriginal(string file, string subfolder)
    {
        var directory = Path.Combine(Path.GetDirectoryName(file)!, subfolder);
        var target = OutputPaths.NextNamed(directory, Path.GetFileNameWithoutExtension(file), Path.GetExtension(file), file, path => File.Exists(path) || Directory.Exists(path));
        Directory.CreateDirectory(directory);
        File.Move(file, target, overwrite: false);
    }

    private static List<string> SafeFiles(string folder)
    {
        try
        {
            return Directory.GetFiles(folder).Where(PresetConverter.CanConvert).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void ScheduleReport()
    {
        try
        {
            _reportTimer.Change(ReportDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // Stopped meanwhile.
        }
    }

    /// <summary>One toast per burst of files instead of one per file.</summary>
    private void Report()
    {
        var converted = Interlocked.Exchange(ref _converted, 0);
        var failed = Interlocked.Exchange(ref _failed, 0);
        var error = Interlocked.Exchange(ref _lastError, null);
        if (converted == 0 && failed == 0)
        {
            return;
        }

        var done = converted == 1 ? "1 file" : string.Create(CultureInfo.InvariantCulture, $"{converted} files");
        if (failed == 0)
        {
            _toast.Show($"Watch folder: converted {done}", ToastKind.Success);
        }
        else
        {
            var failures = string.Create(CultureInfo.InvariantCulture, $"{failed} failed");
            _toast.Show(converted > 0 ? $"Watch folder: converted {done}, {failures}. {error}" : $"Watch folder: {failures}. {error}", ToastKind.Error);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Watching {Count} folder(s) for conversion")]
    private static partial void LogWatching(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A watch folder does not exist; skipped")]
    private static partial void LogMissingFolder(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Watch folder error")]
    private static partial void LogWatcherError(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Watch folder converted {File}")]
    private static partial void LogConverted(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Watch folder conversion failed")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
