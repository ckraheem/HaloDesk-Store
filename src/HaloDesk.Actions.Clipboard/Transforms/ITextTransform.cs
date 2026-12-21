namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>A pure text transformation applied to the clipboard. Implementations never throw.</summary>
public interface ITextTransform
{
    /// <summary>Gets the action id, e.g. <c>clipboard.formatJson</c>.</summary>
    string Id { get; }

    /// <summary>Gets the display title.</summary>
    string Title { get; }

    /// <summary>Gets the Segoe Fluent Icons glyph.</summary>
    string Icon { get; }

    /// <summary>Gets a value indicating whether the transform reads the clipboard (false for generators such as New GUID).</summary>
    bool RequiresInput { get; }

    /// <summary>Transforms <paramref name="input"/>.</summary>
    /// <param name="input">Clipboard text (empty for generators).</param>
    /// <returns>The output, or a user-facing reason why the input is invalid.</returns>
    TransformResult Transform(string input);
}

/// <summary>The outcome of a text transform.</summary>
/// <param name="Output">Transformed text, or <see langword="null"/> on failure.</param>
/// <param name="Error">User-facing reason on failure. Never contains the input text.</param>
public sealed record TransformResult(string? Output, string? Error)
{
    /// <summary>Gets a value indicating whether the transform succeeded.</summary>
    public bool Success => Output is not null;

    /// <summary>Creates a successful result.</summary>
    /// <param name="output">Output text.</param>
    /// <returns>The result.</returns>
    public static TransformResult Ok(string output) => new(output, null);

    /// <summary>Creates a failed result.</summary>
    /// <param name="error">Reason.</param>
    /// <returns>The result.</returns>
    public static TransformResult Fail(string error) => new(null, error);
}
