namespace HaloDesk.Core.Viewing;

/// <summary>Shows text (HTML, JSON, XML, Markdown or plain text) in HaloDesk's viewer window near the pointer.</summary>
public interface IContentViewer
{
    /// <summary>Opens a viewer window for <paramref name="content"/>. Safe to call from any thread.</summary>
    /// <param name="content">What to show.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> once the window is open, otherwise a user-facing error.</returns>
    Task<string?> ShowAsync(ViewerContent content, CancellationToken ct);
}

/// <summary>Content for <see cref="IContentViewer"/>.</summary>
/// <param name="Title">Window title, e.g. "Clipboard" or "Explain".</param>
/// <param name="Text">The text. Never logged.</param>
/// <param name="Kind">How to render it; <see cref="ContentKind.Auto"/> detects it from the text.</param>
public sealed record ViewerContent(string Title, string Text, ContentKind Kind = ContentKind.Auto);

/// <summary>How the viewer renders text.</summary>
public enum ContentKind
{
    /// <summary>Detect from the text (<see cref="ContentSniffer"/>).</summary>
    Auto,

    /// <summary>Plain text, monospace.</summary>
    Text,

    /// <summary>An HTML page or fragment, rendered with scripts off.</summary>
    Html,

    /// <summary>JSON, shown as a collapsible tree.</summary>
    Json,

    /// <summary>XML, shown indented and collapsible.</summary>
    Xml,

    /// <summary>Markdown, rendered.</summary>
    Markdown,
}
