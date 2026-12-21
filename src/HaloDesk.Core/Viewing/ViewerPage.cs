using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace HaloDesk.Core.Viewing;

/// <summary>
/// Builds the HTML page the viewer shows. Every page carries a Content-Security-Policy that blocks scripts, frames, forms and
/// (unless <c>allowRemote</c>) anything loaded from the network, on top of the viewer turning scripts off.
/// </summary>
public static partial class ViewerPage
{
    /// <summary>Builds the page.</summary>
    /// <param name="text">The text to show.</param>
    /// <param name="kind">How to render it (not <see cref="ContentKind.Auto"/>).</param>
    /// <param name="dark">Whether to use dark colors (HTML that sets its own colors keeps them, on white: see <see cref="IsDark"/>).</param>
    /// <param name="source">Show the text itself with line numbers instead of rendering it.</param>
    /// <param name="allowRemote">Let images, styles and fonts load from the web (HTML and Markdown).</param>
    /// <returns>A complete HTML document.</returns>
    public static string Build(string text, ContentKind kind, bool dark, bool source, bool allowRemote)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!source && kind == ContentKind.Html)
        {
            // The policy goes right after any doctype: anything before the doctype would switch the page to quirks mode.
            var start = text.AsSpan().TrimStart();
            var at = text.Length - start.Length;
            if (start.StartsWith("<!doctype", StringComparison.OrdinalIgnoreCase) && text.IndexOf('>', at) is var end and >= 0)
            {
                return string.Concat(text.AsSpan(0, end + 1), Policy(allowRemote) + HtmlDefaults(text, dark), text.AsSpan(end + 1));
            }

            return Policy(allowRemote) + HtmlDefaults(text, dark) + text;
        }

        string body;
        if (source || kind is ContentKind.Text or ContentKind.Auto)
        {
            body = SourceLines(text);
        }
        else
        {
            body = kind switch
            {
                ContentKind.Json => JsonView.Render(text) ?? Banner("Not valid JSON: showing the text.") + SourceLines(text),
                ContentKind.Xml => XmlView.Render(text) ?? Banner("Not valid XML: showing the text.") + SourceLines(text),
                _ => "<article class=\"md\">" + MarkdownHtml.Convert(text) + "</article>",
            };
        }

        var sb = new StringBuilder(body.Length + 4096);
        sb.Append("<!doctype html><html><head><meta charset=\"utf-8\">").Append(Policy(allowRemote)).Append("<style>");
        sb.Append(dark ? DarkColors : LightColors).Append(Styles).Append("</style></head><body>");
        sb.Append(body).Append("</body></html>");
        return sb.ToString();
    }

    /// <summary>
    /// Whether the page has a dark background. HTML with any styling of its own is written for a white page (a mail with
    /// <c>color:#333</c> is unreadable on dark), so it is shown on white in both themes; everything else follows the theme.
    /// </summary>
    /// <param name="text">The text to show.</param>
    /// <param name="kind">How it is rendered.</param>
    /// <param name="dark">Whether HaloDesk uses the dark theme.</param>
    /// <param name="source">Whether the text itself is shown.</param>
    /// <returns><see langword="true"/> for a dark page.</returns>
    public static bool IsDark(string text, ContentKind kind, bool dark, bool source) =>
        dark && (source || kind != ContentKind.Html || !OwnStyling().IsMatch(text));

    /// <summary>
    /// Styles that go before the page's own. A page with styling only gets the light scheme: giving its root a background here
    /// would win over the one it sets on its body.
    /// </summary>
    private static string HtmlDefaults(string text, bool dark) => OwnStyling().IsMatch(text)
        ? "<style>:root{color-scheme:light}</style>"
        : "<style>" + (dark ? DarkColors : LightColors) + "html,body{background:var(--bg);color:var(--fg);font:14px/1.5 'Segoe UI',system-ui,sans-serif}a{color:var(--accent)}img{max-width:100%}</style>";

    [GeneratedRegex(@"<(style|link|font)\b|<[a-z][^>]{0,2000}\s(style|bgcolor|background|color|text)\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OwnStyling();

    /// <summary>HTML-encodes text.</summary>
    /// <param name="text">Text.</param>
    /// <returns>Encoded text.</returns>
    internal static string Encode(string text) => WebUtility.HtmlEncode(text);

    /// <summary>A notice above the content.</summary>
    /// <param name="message">Plain text.</param>
    /// <returns>HTML.</returns>
    internal static string Banner(string message) => $"<div class=\"banner\">{Encode(message)}</div>";

    private static string Policy(bool allowRemote)
    {
        var remote = allowRemote ? " https: http:" : string.Empty;
        return "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'none'; object-src 'none'; frame-src 'none'; form-action 'none'; "
            + $"style-src 'unsafe-inline'{remote}; img-src data:{remote}; font-src data:{remote}; media-src data:{remote}\">";
    }

    private static string SourceLines(string text)
    {
        var sb = new StringBuilder(text.Length + 64);
        sb.Append("<pre class=\"src\">");
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            sb.Append("<span class=\"ln\">").Append(Encode(line)).Append("</span>"); // A block of its own: a line break too would double the spacing.
        }

        return sb.Append("</pre>").ToString();
    }

    private const string LightColors =
        ":root{color-scheme:light;--bg:#fbfbfb;--fg:#1b1b1b;--muted:#6b6b6b;--line:#e3e3e3;--code:#f0f0f0;--key:#8a2be2;--str:#0a7a32;--num:#0b62c4;--lit:#b5480b;--tag:#0b62c4;--attr:#8a2be2;--accent:#0067c0;--banner:#fff4ce}";

    private const string DarkColors =
        ":root{color-scheme:dark;--bg:#202020;--fg:#e8e8e8;--muted:#9a9a9a;--line:#3a3a3a;--code:#2b2b2b;--key:#c792ea;--str:#8fd18f;--num:#7fb8ff;--lit:#f2a66b;--tag:#7fb8ff;--attr:#c792ea;--accent:#4cc2ff;--banner:#433519}";

    private const string Styles =
        "html,body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.5 'Segoe UI',system-ui,sans-serif}"
        + "body{padding:12px 16px}"
        + "pre,code,.tree,.xml{font-family:'Cascadia Mono',Consolas,monospace;font-size:13px}"
        + ".src{margin:0;counter-reset:ln;white-space:pre-wrap;word-break:break-word}"
        + ".src .ln{counter-increment:ln;display:block;padding-left:4.2em;text-indent:-4.2em}"
        + ".src .ln::before{content:counter(ln);display:inline-block;width:3.4em;margin-right:.8em;text-align:right;color:var(--muted);text-indent:0;user-select:none}"
        + ".banner{background:var(--banner);border-radius:6px;padding:6px 10px;margin-bottom:10px}"
        + ".tree,.xml{line-height:1.6}.tree details,.xml details{margin-left:0}.tree .in,.xml .in{margin-left:1.4em;border-left:1px solid var(--line);padding-left:.6em}"
        + "summary{cursor:pointer;list-style:none}summary::-webkit-details-marker{display:none}"
        + "summary::before{content:'\\25BE';display:inline-block;width:1em;color:var(--muted)}details:not([open])>summary::before{content:'\\25B8'}"
        + ".leaf{padding-left:1em}.k{color:var(--key)}.s{color:var(--str)}.n{color:var(--num)}.l{color:var(--lit)}.c{color:var(--muted);font-style:italic}"
        + ".t{color:var(--tag)}.a{color:var(--attr)}"
        + ".md{max-width:60em}.md h1,.md h2{border-bottom:1px solid var(--line);padding-bottom:.2em}"
        + ".md code{background:var(--code);border-radius:4px;padding:.1em .3em}.md pre{background:var(--code);border-radius:6px;padding:10px;overflow:auto}"
        + ".md pre code{padding:0;background:none}.md blockquote{margin:0;padding-left:1em;border-left:3px solid var(--line);color:var(--muted)}"
        + ".md table{border-collapse:collapse}.md th,.md td{border:1px solid var(--line);padding:4px 8px}.md a{color:var(--accent)}.md img{max-width:100%}";

    /// <summary>Formats a count for summaries ("3 items").</summary>
    /// <param name="count">Count.</param>
    /// <param name="noun">Singular noun.</param>
    /// <returns>Text.</returns>
    internal static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? string.Empty : "s")}");
}
