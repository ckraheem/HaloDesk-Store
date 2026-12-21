using System.Text.Json;
using System.Text.RegularExpressions;

namespace HaloDesk.Core.Viewing;

/// <summary>Guesses what kind of text the user copied, for <see cref="ContentKind.Auto"/>.</summary>
public static partial class ContentSniffer
{
    /// <summary>Detects the kind of <paramref name="text"/>.</summary>
    /// <param name="text">The text.</param>
    /// <returns>JSON, XML, HTML, Markdown or plain text; never <see cref="ContentKind.Auto"/>.</returns>
    public static ContentKind Detect(string? text)
    {
        var t = text?.Trim() ?? string.Empty;
        if (t.Length == 0)
        {
            return ContentKind.Text;
        }

        if (t[0] is '{' or '[' && IsJson(t))
        {
            return ContentKind.Json;
        }

        if (t[0] == '<')
        {
            if (t.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
            {
                return ContentKind.Xml;
            }

            if (t.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase) || HtmlTag().IsMatch(t))
            {
                return ContentKind.Html;
            }

            return XmlView.TryParse(t, out _) ? ContentKind.Xml : ContentKind.Text;
        }

        if (HtmlTag().IsMatch(t) && HtmlClosingTag().IsMatch(t))
        {
            return ContentKind.Html;
        }

        return MarkdownSignal().Count(t) >= 2 ? ContentKind.Markdown : ContentKind.Text;
    }

    /// <summary>Resolves <see cref="ContentKind.Auto"/> to a concrete kind.</summary>
    /// <param name="content">Content.</param>
    /// <returns>The kind to render.</returns>
    public static ContentKind Resolve(ViewerContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.Kind == ContentKind.Auto ? Detect(content.Text) : content.Kind;
    }

    private static bool IsJson(string text)
    {
        try
        {
            using var _ = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"<(html|head|body|div|span|p|a|b|i|u|em|strong|br|hr|table|thead|tbody|tr|td|th|ul|ol|li|h[1-6]|img|pre|code|style|section|article|header|footer|nav|font|center|blockquote)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex HtmlTag();

    [GeneratedRegex(@"</[a-z][a-z0-9]*\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex HtmlClosingTag();

    [GeneratedRegex(@"^(#{1,6} \S|\s*[-*+] \S|\s*\d+\. \S|```|> |\|?\s*:?-{3,}:?\s*\|)|\*\*\S[^*\n]*\*\*|\[[^\]\n]+\]\([^)\s]+\)", RegexOptions.Multiline | RegexOptions.CultureInvariant, 200)]
    private static partial Regex MarkdownSignal();
}
