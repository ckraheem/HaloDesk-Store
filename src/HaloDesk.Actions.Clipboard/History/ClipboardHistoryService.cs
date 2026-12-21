using System.Globalization;
using System.Text;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Rings;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Clipboard.History;

/// <summary>
/// Records copied text in the <see cref="ClipboardHistoryStore"/> (respecting the privacy rules of <see cref="IClipboardMonitor"/>
/// and the limits in <c>settings.json</c>) and provides the <c>clipboard.history</c> slices. Never logs clipboard contents.
/// </summary>
public sealed partial class ClipboardHistoryService : IPinnableRingItemProvider, IDisposable
{
    /// <summary>Provider id used in <c>rings.json</c>.</summary>
    public const string ProviderId = "clipboard.history";

    private const int PreviewLength = 20;
    private const int TooltipLength = 400;
    private const string EntryIcon = "\uE8C8";
    private const string PinnedIcon = "\uE718";

    private readonly IClipboardMonitor _monitor;
    private readonly ClipboardHistoryStore _store;
    private readonly IConfigStore _config;
    private readonly ILogger<ClipboardHistoryService> _logger;
    private bool _started;

    /// <summary>Initializes a new instance of the <see cref="ClipboardHistoryService"/> class.</summary>
    /// <param name="monitor">Clipboard monitor.</param>
    /// <param name="store">History store.</param>
    /// <param name="config">Settings (history on/off and limits).</param>
    /// <param name="logger">Logger.</param>
    public ClipboardHistoryService(IClipboardMonitor monitor, ClipboardHistoryStore store, IConfigStore config, ILogger<ClipboardHistoryService> logger)
    {
        _monitor = monitor;
        _store = store;
        _config = config;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Id => ProviderId;

    /// <summary>Creates the database and starts recording. Call once on the UI thread.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _store.Initialize();
        Prune();
        _monitor.TextCopied += OnTextCopied;
        _monitor.StartListening();
        _started = true;
        var count = _store.Count();
        LogStarted(_logger, count);
    }

    /// <summary>Deletes every unpinned entry.</summary>
    /// <returns>Number of deleted entries.</returns>
    public int Clear()
    {
        var deleted = _store.Clear();
        LogCleared(_logger, deleted);
        return deleted;
    }

    /// <summary>Gets the text of an entry, for pasting.</summary>
    /// <param name="id">Entry id.</param>
    /// <returns>The text, or <see langword="null"/> if it no longer exists.</returns>
    public string? GetText(long id) => _store.Get(id)?.Text;

    /// <inheritdoc />
    public IReadOnlyList<RingItem> GetItems(ActionContext context, int count)
    {
        try
        {
            return _store.GetRecent(count).Select(ToRingItem).ToList();
        }
#pragma warning disable CA1031 // A broken database must not break the ring; the slots show as empty.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogReadFailed(_logger, ex);
            return [];
        }
    }

    /// <inheritdoc />
    public bool? TogglePin(RingItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Args?.TryGetValue("id", out var raw) != true || !long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }

        var entry = _store.Get(id);
        if (entry is null)
        {
            return null;
        }

        _store.SetPinned(id, !entry.Pinned);
        return !entry.Pinned;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_started)
        {
            _monitor.TextCopied -= OnTextCopied;
            _monitor.StopListening();
        }
    }

    /// <summary>A one-line preview: the first non-blank line, whitespace collapsed, truncated.</summary>
    /// <param name="text">Entry text.</param>
    /// <param name="maxLength">Maximum characters, including the ellipsis.</param>
    /// <returns>The preview.</returns>
    public static string Preview(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? string.Empty;
        var collapsed = new StringBuilder(Math.Min(line.Length, maxLength + 1));
        foreach (var c in line)
        {
            if (char.IsWhiteSpace(c))
            {
                if (collapsed.Length > 0 && collapsed[^1] != ' ')
                {
                    collapsed.Append(' ');
                }
            }
            else
            {
                collapsed.Append(c);
            }

            if (collapsed.Length > maxLength)
            {
                break;
            }
        }

        var result = collapsed.ToString();
        var hasMore = result.Length > maxLength || text.Trim().Length > line.Length;
        return result.Length > maxLength ? result[..(maxLength - 1)] + "\u2026" : hasMore ? result + "\u2026" : result;
    }

    private static RingItem ToRingItem(ClipboardEntry entry) => new(
        Title: Preview(entry.Text, PreviewLength),
        Icon: entry.Pinned ? PinnedIcon : EntryIcon,
        ActionId: PasteHistoryAction.ActionId,
        Args: new Dictionary<string, string> { ["id"] = entry.Id.ToString(CultureInfo.InvariantCulture) },
        Description: (entry.Pinned ? "Pinned. " : string.Empty)
            + (entry.Text.Length > TooltipLength ? entry.Text[..TooltipLength] + "\u2026" : entry.Text));

    private void OnTextCopied(object? sender, ClipboardTextEventArgs e)
    {
        try
        {
            var settings = _config.Settings;
            if (!settings.ClipboardHistory || string.IsNullOrWhiteSpace(e.Text) || IsExcluded(settings, e.OwnerProcess))
            {
                return;
            }

            _store.Add(e.Text);
            Prune();
        }
#pragma warning disable CA1031 // Recording is best effort; never surface an exception to the monitor.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogWriteFailed(_logger, ex);
        }
    }

    /// <summary>Gets a value indicating whether the copying app is on the <c>clipboardExcludedApps</c> list (process name, <c>.exe</c> optional, any case).</summary>
    /// <param name="settings">Settings.</param>
    /// <param name="ownerProcess">Process name of the app that copied, or empty if unknown.</param>
    /// <returns><see langword="true"/> if the text must not be recorded.</returns>
    public static bool IsExcluded(AppSettings settings, string ownerProcess)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrEmpty(ownerProcess))
        {
            return false;
        }

        return settings.ClipboardExcludedApps.Any(app =>
            string.Equals(Path.GetFileNameWithoutExtension(app.Trim()), ownerProcess, StringComparison.OrdinalIgnoreCase));
    }

    private void Prune()
    {
        var settings = _config.Settings;
        _store.Prune(settings.ClipboardHistoryLimit, TimeSpan.FromDays(settings.ClipboardHistoryDays));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Clipboard history started ({Count} entries)")]
    private static partial void LogStarted(ILogger logger, long count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clipboard history cleared ({Count} entries)")]
    private static partial void LogCleared(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading clipboard history failed")]
    private static partial void LogReadFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recording clipboard history failed")]
    private static partial void LogWriteFailed(ILogger logger, Exception ex);
}
