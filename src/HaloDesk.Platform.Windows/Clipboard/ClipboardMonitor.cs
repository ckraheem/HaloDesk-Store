using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Interop;
using HaloDesk.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace HaloDesk.Platform.Windows.Clipboard;

/// <summary>
/// Listens with <c>AddClipboardFormatListener</c> and reports copied text. Content marked private by its owner
/// (password managers) is skipped. Never logs clipboard contents.
/// </summary>
public sealed partial class ClipboardMonitor : IClipboardMonitor, IDisposable
{
    private const int ReadAttempts = 8;

    private readonly MessageWindow _window;
    private readonly ILogger<ClipboardMonitor> _logger;
    private readonly SemaphoreSlim _readGate = new(1, 1);
    private bool _listening;
    private uint _lastSequence;
    private string? _lastText;

    /// <summary>Initializes a new instance of the <see cref="ClipboardMonitor"/> class.</summary>
    /// <param name="window">Message window that receives <c>WM_CLIPBOARDUPDATE</c>.</param>
    /// <param name="logger">Logger.</param>
    public ClipboardMonitor(MessageWindow window, ILogger<ClipboardMonitor> logger)
    {
        _window = window;
        _logger = logger;
    }

    /// <inheritdoc />
    public event EventHandler<ClipboardTextEventArgs>? TextCopied;

    /// <inheritdoc />
    public string? LastText => Volatile.Read(ref _lastText);

    /// <inheritdoc />
    public void StartListening()
    {
        if (_listening)
        {
            return;
        }

        _window.Message += OnMessage;
        _listening = PInvoke.AddClipboardFormatListener((HWND)_window.Handle);
        if (!_listening)
        {
            _window.Message -= OnMessage;
            LogListenFailed(_logger);
        }
    }

    /// <inheritdoc />
    public void StopListening()
    {
        if (!_listening)
        {
            return;
        }

        PInvoke.RemoveClipboardFormatListener((HWND)_window.Handle);
        _window.Message -= OnMessage;
        _listening = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        StopListening();
        _readGate.Dispose();
    }

    private bool OnMessage(uint msg, nuint wParam, nint lParam)
    {
        if (msg != PInvoke.WM_CLIPBOARDUPDATE)
        {
            return false;
        }

        // Read off the UI thread: an owner using delayed rendering can take a while to produce the data.
        var sequence = PInvoke.GetClipboardSequenceNumber();
        // The owner is read now, while it is still the app that just copied.
        var owner = ProcessNames.FromWindow(PInvoke.GetClipboardOwner());
        _ = Task.Run(() => ReadAsync(sequence, owner));
        return true;
    }

    private async Task ReadAsync(uint sequence, string owner)
    {
        await _readGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (sequence == _lastSequence)
            {
                return;
            }

            _lastSequence = sequence;
            for (var attempt = 1; attempt <= ReadAttempts; attempt++)
            {
                switch (ClipboardReader.TryRead(_window.Handle, respectPrivacy: true, out var text))
                {
                    case ClipboardReader.ReadStatus.Text when !string.IsNullOrEmpty(text):
                        Volatile.Write(ref _lastText, text);
                        TextCopied?.Invoke(this, new ClipboardTextEventArgs(text, owner));
                        return;
                    case ClipboardReader.ReadStatus.Private:
                        LogSkippedPrivate(_logger);
                        return;
                    case ClipboardReader.ReadStatus.Busy:
                        await Task.Delay(25 * attempt).ConfigureAwait(false);
                        continue;
                    default:
                        return;
                }
            }
        }
#pragma warning disable CA1031 // A failed read (or a failing subscriber) must not take down the listener.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogReadFailed(_logger, ex);
        }
        finally
        {
            _readGate.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AddClipboardFormatListener failed; clipboard history is off")]
    private static partial void LogListenFailed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Skipped clipboard content marked private by its owner")]
    private static partial void LogSkippedPrivate(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the clipboard failed")]
    private static partial void LogReadFailed(ILogger logger, Exception ex);
}
