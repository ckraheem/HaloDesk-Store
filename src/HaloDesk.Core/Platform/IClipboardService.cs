namespace HaloDesk.Core.Platform;

/// <summary>Reads and writes the system clipboard.</summary>
public interface IClipboardService
{
    /// <summary>Replaces the clipboard contents with Unicode text, retrying briefly if another process holds the clipboard.</summary>
    /// <param name="text">Text to place on the clipboard.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> if the clipboard was set.</returns>
    Task<bool> SetTextAsync(string text, CancellationToken ct);

    /// <summary>Reads the clipboard as Unicode text, retrying briefly if another process holds the clipboard.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The text, or <see langword="null"/> if the clipboard holds no text or could not be opened.</returns>
    Task<string?> GetTextAsync(CancellationToken ct);

    /// <summary>
    /// Reads the HTML a browser, Outlook or Word put on the clipboard with the text (the <c>HTML Format</c>), as the copied
    /// fragment. Never logged.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The HTML fragment, or <see langword="null"/> if the clipboard holds no HTML.</returns>
    Task<string?> GetHtmlAsync(CancellationToken ct) => Task.FromResult<string?>(null);
}
