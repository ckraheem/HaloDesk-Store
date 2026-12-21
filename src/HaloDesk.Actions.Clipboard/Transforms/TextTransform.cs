namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>Base class: rejects empty input and turns unexpected exceptions into failures, so <see cref="Transform"/> never throws.</summary>
public abstract class TextTransform : ITextTransform
{
    /// <inheritdoc />
    public abstract string Id { get; }

    /// <inheritdoc />
    public abstract string Title { get; }

    /// <inheritdoc />
    public abstract string Icon { get; }

    /// <inheritdoc />
    public virtual bool RequiresInput => true;

    /// <inheritdoc />
    public TransformResult Transform(string input)
    {
        input ??= string.Empty;
        if (RequiresInput && string.IsNullOrWhiteSpace(input))
        {
            return TransformResult.Fail("The clipboard has no text.");
        }

        try
        {
            return Apply(input);
        }
#pragma warning disable CA1031 // Transforms report failures as results, never as exceptions.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return TransformResult.Fail($"{Title} failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>Applies the transform to non-empty input.</summary>
    /// <param name="input">Input text.</param>
    /// <returns>The result.</returns>
    protected abstract TransformResult Apply(string input);
}
