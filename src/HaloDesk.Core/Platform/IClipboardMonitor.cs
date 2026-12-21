namespace HaloDesk.Core.Platform;

/// <summary>
/// Reports text copied to the clipboard by any app. Content that password managers and other apps mark as private
/// (<c>ExcludeClipboardContentFromMonitorProcessing</c>, <c>CanIncludeInClipboardHistory = 0</c>, <c>Clipboard Viewer Ignore</c>)
/// is never reported.
/// </summary>
public interface IClipboardMonitor
{
    /// <summary>Raised on a thread-pool thread with the copied text. Handlers must never log the text.</summary>
    event EventHandler<ClipboardTextEventArgs>? TextCopied;

    /// <summary>Gets the most recent reported text, or <see langword="null"/>.</summary>
    string? LastText { get; }

    /// <summary>Starts listening. Call once on the UI thread.</summary>
    void StartListening();

    /// <summary>Stops listening.</summary>
    void StopListening();
}

/// <summary>Text copied to the clipboard.</summary>
/// <param name="text">The text.</param>
/// <param name="ownerProcess">Process name (without <c>.exe</c>) of the app that put it there, or empty if unknown.</param>
public sealed class ClipboardTextEventArgs(string text, string ownerProcess = "") : EventArgs
{
    /// <summary>Gets the copied text.</summary>
    public string Text { get; } = text;

    /// <summary>Gets the process name of the app that put the text on the clipboard, or empty if unknown.</summary>
    public string OwnerProcess { get; } = ownerProcess;
}
