using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>Shared JSON re-writer for <see cref="FormatJsonTransform"/> and <see cref="MinifyJsonTransform"/>.</summary>
public abstract class JsonTransform : TextTransform
{
    private static readonly JsonDocumentOptions ReadOptions = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>Gets a value indicating whether to indent the output.</summary>
    protected abstract bool Indented { get; }

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(input, ReadOptions);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line
                ? string.Create(CultureInfo.InvariantCulture, $" (line {line + 1}, column {ex.BytePositionInLine + 1})")
                : string.Empty;
            return TransformResult.Fail($"The clipboard is not valid JSON{where}.");
        }

        using (document)
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
            {
                Indented = Indented,
                IndentSize = 2,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep non-ASCII text readable
            }))
            {
                document.WriteTo(writer);
            }

            return TransformResult.Ok(Encoding.UTF8.GetString(stream.ToArray()));
        }
    }
}

/// <summary><c>clipboard.formatJson</c>: pretty-prints JSON with two-space indentation.</summary>
public sealed class FormatJsonTransform : JsonTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.formatJson";

    /// <inheritdoc />
    public override string Title => "Format JSON";

    /// <inheritdoc />
    public override string Icon => "\uE943";

    /// <inheritdoc />
    protected override bool Indented => true;
}

/// <summary><c>clipboard.minifyJson</c>: removes all insignificant whitespace from JSON.</summary>
public sealed class MinifyJsonTransform : JsonTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.minifyJson";

    /// <inheritdoc />
    public override string Title => "Minify JSON";

    /// <inheritdoc />
    public override string Icon => "\uE943";

    /// <inheritdoc />
    protected override bool Indented => false;
}
