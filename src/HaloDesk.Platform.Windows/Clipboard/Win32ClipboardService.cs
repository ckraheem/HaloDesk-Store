using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;

namespace HaloDesk.Platform.Windows.Clipboard;

/// <summary>Writes Unicode text to the clipboard with the Win32 API. Safe to call from any thread.</summary>
public sealed class Win32ClipboardService : IClipboardService
{
    private const uint CfUnicodeText = 13;
    private const int Attempts = 10;

    private readonly MessageWindow _owner;

    /// <summary>Initializes a new instance of the <see cref="Win32ClipboardService"/> class.</summary>
    /// <param name="owner">Window that owns the clipboard while we write to it.</param>
    public Win32ClipboardService(MessageWindow owner) => _owner = owner;

    /// <inheritdoc />
    public async Task<bool> SetTextAsync(string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (TrySetText(text))
            {
                return true;
            }

            // Another process (often a clipboard manager) has the clipboard open; it usually releases it within milliseconds.
            await Task.Delay(20, ct).ConfigureAwait(false);
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<string?> GetTextAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            // Explicit user actions (transforms) may read private content: the user asked for it and nothing is stored.
            var status = ClipboardReader.TryRead(_owner.Handle, respectPrivacy: false, out var text);
            if (status != ClipboardReader.ReadStatus.Busy)
            {
                return text;
            }

            await Task.Delay(20, ct).ConfigureAwait(false);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<string?> GetHtmlAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var status = ClipboardReader.TryReadHtml(_owner.Handle, out var html);
            if (status != ClipboardReader.ReadStatus.Busy)
            {
                return html;
            }

            await Task.Delay(20, ct).ConfigureAwait(false);
        }

        return null;
    }

    private unsafe bool TrySetText(string text)
    {
        if (!PInvoke.OpenClipboard((HWND)_owner.Handle))
        {
            return false;
        }

        try
        {
            if (!PInvoke.EmptyClipboard())
            {
                return false;
            }

            var bytes = (nuint)((text.Length + 1) * sizeof(char));
            var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, bytes);
            if (memory.IsNull)
            {
                return false;
            }

            var target = PInvoke.GlobalLock(memory);
            if (target is null)
            {
                PInvoke.GlobalFree(memory);
                return false;
            }

            fixed (char* source = text)
            {
                Buffer.MemoryCopy(source, target, (long)bytes, text.Length * sizeof(char));
            }

            ((char*)target)[text.Length] = '\0';
            PInvoke.GlobalUnlock(memory);

            if (PInvoke.SetClipboardData(CfUnicodeText, (HANDLE)memory.Value).IsNull)
            {
                PInvoke.GlobalFree(memory);
                return false;
            }

            // The system owns the memory now.
            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }
}
