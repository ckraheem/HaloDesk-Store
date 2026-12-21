using System.Text;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>word.convert</c>: converts Word documents (DOCX, DOC, RTF, ODT, …) to another document format.
/// Args: <c>format</c> = <c>docx</c>, <c>doc</c>, <c>rtf</c>, <c>odt</c>, <c>txt</c>, <c>html</c> or <c>md</c> (Markdown).
/// Output goes next to the source as <c>name (converted).ext</c>.
/// </summary>
public sealed class WordConvertAction : ConversionAction
{
    /// <summary>The formats this action writes, by the <c>format</c> argument.</summary>
    public static readonly IReadOnlySet<string> Formats =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "docx", "doc", "rtf", "odt", "txt", "html", "md" };

    /// <summary>Formats read without an office suite.</summary>
    private static readonly HashSet<string> OpenXml = new(StringComparer.OrdinalIgnoreCase) { ".docx", ".docm", ".dotx" };

    private static readonly IReadOnlySet<string> Sources =
        new HashSet<string>(FileTypes.Word.Append(".odt"), StringComparer.OrdinalIgnoreCase);

    private readonly IOfficeApps _office;

    /// <summary>Initializes a new instance of the <see cref="WordConvertAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    /// <param name="office">The office suite on this PC.</param>
    public WordConvertAction(IToastService toast, IOfficeApps office)
        : base(toast) => _office = office;

    /// <inheritdoc />
    public override string Id => "word.convert";

    /// <inheritdoc />
    public override string Title => "Convert document";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override IReadOnlySet<string> Accepts => Sources;

    /// <inheritdoc />
    protected override int MaxParallelism => 2;

    /// <inheritdoc />
    protected override string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context) =>
        Formats.Contains(ActionArgs.Get(args, "format") ?? string.Empty)
            ? null
            : $"Set \"format\" to one of: {string.Join(", ", Formats)}.";

    /// <inheritdoc />
    protected override string ProgressTitle(IReadOnlyDictionary<string, string> args) =>
        $"Converting to {(ActionArgs.Get(args, "format") ?? string.Empty).ToUpperInvariant()}";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        var format = ActionArgs.Get(args, "format")!.ToLowerInvariant();
        var extension = "." + format;
        if (string.Equals(Path.GetExtension(source), extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"{Path.GetFileName(source)} is already {extension}");
        }

        var output = await WriteOutputAsync(
            source,
            extension,
            "converted",
            path => format is "txt" or "html" or "md" ? WriteTextAsync(source, path, format, ct) : _office.ConvertAsync(source, path, format, ct)).ConfigureAwait(false);
        return [output];
    }

    /// <summary>Writes the text formats itself. An old or OpenDocument file becomes a .docx first, which needs an office suite.</summary>
    private async Task WriteTextAsync(string source, string output, string format, CancellationToken ct)
    {
        string? folder = null;
        try
        {
            var docx = source;
            if (!OpenXml.Contains(Path.GetExtension(source)))
            {
                folder = _office.CreateWorkFolder();
                docx = Path.Combine(folder, "document.docx");
                await _office.ConvertAsync(source, docx, "docx", ct).ConfigureAwait(false);
            }

            await Task.Run(
                () =>
                {
                    var document = WordText.Read(docx);
                    ct.ThrowIfCancellationRequested();
                    var text = format switch
                    {
                        "md" => document.ToMarkdown(),
                        "html" => document.ToHtml(Path.GetFileNameWithoutExtension(source)),
                        _ => document.ToPlainText(),
                    };
                    File.WriteAllText(output, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: format == "txt"));
                },
                ct).ConfigureAwait(false);
        }
        finally
        {
            if (folder is not null)
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
