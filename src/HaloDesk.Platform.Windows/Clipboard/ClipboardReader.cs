using System.Runtime.InteropServices;
using Windows.Win32;
using HaloDesk.Core.Viewing;
using Windows.Win32.Foundation;

namespace HaloDesk.Platform.Windows.Clipboard;

/// <summary>Low-level clipboard reads shared by <see cref="Win32ClipboardService"/> and <see cref="ClipboardMonitor"/>.</summary>
internal static class ClipboardReader
{
    /// <summary>Largest text read from the clipboard (characters); larger content is ignored.</summary>
    public const int MaxTextLength = 1_000_000;

    private const uint CfUnicodeText = 13;

    // Formats apps set to keep content out of clipboard managers and history (password managers, banking apps).
    private static readonly uint ExcludeFromMonitor = PInvoke.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    private static readonly uint CanIncludeInHistory = PInvoke.RegisterClipboardFormat("CanIncludeInClipboardHistory");
    private static readonly uint ViewerIgnore = PInvoke.RegisterClipboardFormat("Clipboard Viewer Ignore");
    private static readonly uint HtmlFormat = PInvoke.RegisterClipboardFormat("HTML Format");

    /// <summary>Result of a clipboard read.</summary>
    public enum ReadStatus
    {
        /// <summary>Text was read.</summary>
        Text,

        /// <summary>The clipboard holds no text, or it is too large.</summary>
        NoText,

        /// <summary>The owner marked the content as private.</summary>
        Private,

        /// <summary>Another process holds the clipboard open.</summary>
        Busy,
    }

    /// <summary>Opens the clipboard once and reads its text.</summary>
    /// <param name="owner">Window to associate with the open clipboard.</param>
    /// <param name="respectPrivacy">When true, content marked private returns <see cref="ReadStatus.Private"/>.</param>
    /// <param name="text">The text when <see cref="ReadStatus.Text"/> is returned.</param>
    /// <returns>What was found.</returns>
    public static unsafe ReadStatus TryRead(nint owner, bool respectPrivacy, out string? text)
    {
        text = null;
        if (respectPrivacy && (IsAvailable(ExcludeFromMonitor) || IsAvailable(ViewerIgnore)))
        {
            return ReadStatus.Private;
        }

        if (!IsAvailable(CfUnicodeText))
        {
            return ReadStatus.NoText;
        }

        if (!PInvoke.OpenClipboard((HWND)owner))
        {
            return ReadStatus.Busy;
        }

        try
        {
            if (respectPrivacy && IsAvailable(CanIncludeInHistory) && ReadDword(CanIncludeInHistory) == 0)
            {
                return ReadStatus.Private;
            }

            var handle = PInvoke.GetClipboardData(CfUnicodeText);
            if (handle.IsNull)
            {
                return ReadStatus.NoText;
            }

            var memory = (HGLOBAL)handle.Value;
            var bytes = (long)(ulong)PInvoke.GlobalSize(memory);
            var pointer = (char*)PInvoke.GlobalLock(memory);
            if (pointer is null)
            {
                return ReadStatus.NoText;
            }

            try
            {
                // The buffer is NUL-terminated, but never read past the allocation if it is not.
                var maxChars = (int)Math.Min(bytes / sizeof(char), MaxTextLength + 1L);
                var length = new ReadOnlySpan<char>(pointer, maxChars).IndexOf('\0');
                if (length < 0)
                {
                    length = maxChars;
                }

                if (length > MaxTextLength)
                {
                    return ReadStatus.NoText;
                }

                text = new string(pointer, 0, length);
                return ReadStatus.Text;
            }
            finally
            {
                PInvoke.GlobalUnlock(memory);
            }
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>
    /// Opens the clipboard once and reads its <c>HTML Format</c> (CF_HTML): UTF-8 text with a header of byte offsets. Returns the
    /// whole HTML document the source app wrote (or just the fragment when the document offsets are missing).
    /// </summary>
    /// <param name="owner">Window to associate with the open clipboard.</param>
    /// <param name="html">The HTML when <see cref="ReadStatus.Text"/> is returned.</param>
    /// <returns>What was found.</returns>
    public static unsafe ReadStatus TryReadHtml(nint owner, out string? html)
    {
        html = null;
        if (!IsAvailable(HtmlFormat))
        {
            return ReadStatus.NoText;
        }

        if (!PInvoke.OpenClipboard((HWND)owner))
        {
            return ReadStatus.Busy;
        }

        try
        {
            var handle = PInvoke.GetClipboardData(HtmlFormat);
            if (handle.IsNull)
            {
                return ReadStatus.NoText;
            }

            var memory = (HGLOBAL)handle.Value;
            var size = (long)(ulong)PInvoke.GlobalSize(memory);
            if (size <= 0 || size > MaxTextLength * 4L)
            {
                return ReadStatus.NoText;
            }

            var pointer = (byte*)PInvoke.GlobalLock(memory);
            if (pointer is null)
            {
                return ReadStatus.NoText;
            }

            try
            {
                var bytes = new ReadOnlySpan<byte>(pointer, (int)size);
                var end = bytes.IndexOf((byte)0);
                html = ClipboardHtml.Extract(end < 0 ? bytes : bytes[..end]);
                return html is null ? ReadStatus.NoText : ReadStatus.Text;
            }
            finally
            {
                PInvoke.GlobalUnlock(memory);
            }
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private static bool IsAvailable(uint format) => format != 0 && PInvoke.IsClipboardFormatAvailable(format);

    private static unsafe uint? ReadDword(uint format)
    {
        var handle = PInvoke.GetClipboardData(format);
        if (handle.IsNull)
        {
            return null;
        }

        var memory = (HGLOBAL)handle.Value;
        if ((ulong)PInvoke.GlobalSize(memory) < sizeof(uint))
        {
            return null;
        }

        var pointer = PInvoke.GlobalLock(memory);
        if (pointer is null)
        {
            return null;
        }

        try
        {
            return (uint)Marshal.ReadInt32((nint)pointer);
        }
        finally
        {
            PInvoke.GlobalUnlock(memory);
        }
    }
}
