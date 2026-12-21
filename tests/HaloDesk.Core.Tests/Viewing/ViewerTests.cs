using System.Text;
using HaloDesk.Core.Viewing;

namespace HaloDesk.Core.Tests.Viewing;

public class ViewerTests
{
    [Theory]
    [InlineData("{\"a\": 1}", ContentKind.Json)]
    [InlineData("[1, 2, 3]", ContentKind.Json)]
    [InlineData("<?xml version=\"1.0\"?><root/>", ContentKind.Xml)]
    [InlineData("<order id=\"1\"><line/></order>", ContentKind.Xml)]
    [InlineData("<!DOCTYPE html><html><body>x</body></html>", ContentKind.Html)]
    [InlineData("<div><b>Hello</b></div>", ContentKind.Html)]
    [InlineData("Dear team, <b>note</b> the change.</b>", ContentKind.Html)]
    [InlineData("# Title\n\n- one\n- two", ContentKind.Markdown)]
    [InlineData("just some words", ContentKind.Text)]
    [InlineData("{ not json", ContentKind.Text)]
    [InlineData("", ContentKind.Text)]
    public void Sniffer_detects_the_format(string text, ContentKind expected) => ContentSniffer.Detect(text).Should().Be(expected);

    [Fact]
    public void Every_page_blocks_scripts_and_remote_loads_unless_allowed()
    {
        foreach (var kind in new[] { ContentKind.Text, ContentKind.Json, ContentKind.Xml, ContentKind.Markdown, ContentKind.Html })
        {
            var page = ViewerPage.Build("<p>x</p>", kind, dark: false, source: false, allowRemote: false);
            page.Should().Contain("Content-Security-Policy").And.Contain("script-src 'none'").And.NotContain("https:");
        }

        ViewerPage.Build("<p>x</p>", ContentKind.Html, false, false, allowRemote: true).Should().Contain("img-src data: https: http:");
    }

    [Fact]
    public void Html_keeps_its_doctype_first_so_it_is_not_in_quirks_mode()
    {
        var page = ViewerPage.Build("  <!DOCTYPE html><html><body>x</body></html>", ContentKind.Html, false, false, false);

        page.TrimStart().Should().StartWith("<!DOCTYPE html><meta http-equiv=\"Content-Security-Policy\"");
    }

    [Fact]
    public void Html_without_styling_follows_the_theme()
    {
        var dark = ViewerPage.Build("<p>x</p>", ContentKind.Html, dark: true, source: false, allowRemote: false);
        var light = ViewerPage.Build("<p>x</p>", ContentKind.Html, dark: false, source: false, allowRemote: false);

        dark.Should().Contain("color-scheme:dark").And.Contain("background:var(--bg)");
        light.Should().Contain("color-scheme:light").And.Contain("background:var(--bg)");
        ViewerPage.IsDark("<p>x</p>", ContentKind.Html, dark: true, source: false).Should().BeTrue();
        ViewerPage.IsDark("<p>x</p>", ContentKind.Html, dark: false, source: false).Should().BeFalse();
    }

    [Theory]
    [InlineData("<p style=\"color:#333\">x</p>")]
    [InlineData("<style>body{background:#111}</style><p>x</p>")]
    [InlineData("<table width=\"100\" bgcolor=\"#ffffff\"><tr><td>x</td></tr></table>")]
    [InlineData("<font color=\"navy\">x</font>")]
    public void Html_with_its_own_styling_is_shown_on_white_in_both_themes(string html)
    {
        var page = ViewerPage.Build(html, ContentKind.Html, dark: true, source: false, allowRemote: false);

        page.Should().Contain("color-scheme:light").And.NotContain("background:var(--bg)").And.EndWith(html);
        ViewerPage.IsDark(html, ContentKind.Html, dark: true, source: false).Should().BeFalse();
        ViewerPage.IsDark(html, ContentKind.Html, dark: true, source: true).Should().BeTrue();
    }

    [Fact]
    public void Source_lines_are_not_double_spaced() =>
        ViewerPage.Build("a\nb", ContentKind.Text, false, false, false).Should().Contain("<span class=\"ln\">a</span><span class=\"ln\">b</span>");

    [Fact]
    public void Source_view_encodes_the_text()
    {
        var page = ViewerPage.Build("<script>alert(1)</script>\nline 2", ContentKind.Html, dark: true, source: true, allowRemote: false);

        page.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;").And.NotContain("<script>");
        page.Should().Contain("<span class=\"ln\">line 2</span>");
    }

    [Fact]
    public void Json_renders_as_a_tree_with_encoded_values()
    {
        var page = ViewerPage.Build("{\"name\":\"<b>x</b>\",\"list\":[1,true,null],\"empty\":{}}", ContentKind.Json, false, false, false);

        page.Should().Contain("<details open>").And.Contain("3 items").And.Contain("&quot;&lt;b&gt;x&lt;/b&gt;&quot;");
        page.Should().Contain("<span class=\"l\">true</span>").And.Contain("{}");
    }

    [Fact]
    public void Invalid_json_or_xml_falls_back_to_the_text_with_a_notice()
    {
        ViewerPage.Build("{ broken", ContentKind.Json, false, false, false).Should().Contain("Not valid JSON");
        ViewerPage.Build("<a><b></a>", ContentKind.Xml, false, false, false).Should().Contain("Not valid XML");
    }

    [Fact]
    public void Xml_never_expands_external_entities()
    {
        const string xxe = "<?xml version=\"1.0\"?><!DOCTYPE r [<!ENTITY x SYSTEM \"file:///c:/windows/win.ini\">]><r>&x;</r>";

        var page = ViewerPage.Build(xxe, ContentKind.Xml, false, false, false);

        page.Should().NotContain("[fonts]").And.NotContain("for 16-bit app support");
    }

    [Fact]
    public void Xml_renders_elements_and_attributes()
    {
        var page = ViewerPage.Build("<order id=\"7\"><item sku=\"A&amp;B\">2</item><note/></order>", ContentKind.Xml, false, false, false);

        page.Should().Contain("&lt;order").And.Contain("<span class=\"a\">id</span>").And.Contain("A&amp;B").And.Contain("&lt;/item&gt;");
    }

    [Fact]
    public void Markdown_renders_blocks_and_never_raw_html()
    {
        const string md = "# Title\n\nSome **bold**, *em* and `code <x>`.\n\n- one\n  - nested\n- two\n\n1. first\n2. second\n\n> quote\n\n```sql\nSELECT 1 < 2\n```\n\n| A | B |\n|---|--:|\n| 1 | 2 |\n\n<script>alert(1)</script>\n\n[site](https://example.com) [bad](javascript:alert(1))";

        var html = MarkdownHtml.Convert(md);

        html.Should().Contain("<h1>Title</h1>").And.Contain("<strong>bold</strong>").And.Contain("<em>em</em>").And.Contain("<code>code &lt;x&gt;</code>");
        html.Should().Contain("<ul><li>one<ul><li>nested</li></ul></li><li>two</li></ul>").And.Contain("<ol><li>first</li><li>second</li></ol>");
        html.Should().Contain("<blockquote><p>quote</p></blockquote>").And.Contain("<pre><code>SELECT 1 &lt; 2</code></pre>");
        html.Should().Contain("<th>A</th>").And.Contain("<td style=\"text-align:right\">2</td>");
        html.Should().Contain("&lt;script&gt;").And.NotContain("<script>");
        html.Should().Contain("<a href=\"https://example.com\">site</a>").And.NotContain("javascript:");
    }

    [Fact]
    public void Clipboard_html_format_returns_the_document()
    {
        const string html = "<html><body><!--StartFragment--><b>Hi</b><!--EndFragment--></body></html>";
        var header = "Version:0.9\r\nStartHTML:0000000000\r\nEndHTML:0000000000\r\nStartFragment:0000000000\r\nEndFragment:0000000000\r\n";
        var start = header.Length;
        var fragmentStart = start + html.IndexOf("<b>", StringComparison.Ordinal);
        var full = header
            .Replace("StartHTML:0000000000", $"StartHTML:{start:D10}", StringComparison.Ordinal)
            .Replace("EndHTML:0000000000", $"EndHTML:{start + html.Length:D10}", StringComparison.Ordinal)
            .Replace("StartFragment:0000000000", $"StartFragment:{fragmentStart:D10}", StringComparison.Ordinal)
            .Replace("EndFragment:0000000000", $"EndFragment:{fragmentStart + 9:D10}", StringComparison.Ordinal) + html;

        ClipboardHtml.Extract(Encoding.UTF8.GetBytes(full)).Should().Be(html);
        // Without document offsets (StartHTML:-1), the fragment is used.
        var fragmentOnly = "Version:0.9\r\nStartHTML:-1\r\nEndHTML:-1\r\nStartFragment:0000000000\r\nEndFragment:0000000000\r\n";
        var at = fragmentOnly.Length;
        fragmentOnly = fragmentOnly
            .Replace("StartFragment:0000000000", $"StartFragment:{at:D10}", StringComparison.Ordinal)
            .Replace("EndFragment:0000000000", $"EndFragment:{at + 9:D10}", StringComparison.Ordinal) + "<b>Hi</b>";
        ClipboardHtml.Extract(Encoding.UTF8.GetBytes(fragmentOnly)).Should().Be("<b>Hi</b>");
        ClipboardHtml.Extract(Encoding.UTF8.GetBytes("no header here")).Should().BeNull();
        ClipboardHtml.Extract(Encoding.UTF8.GetBytes("StartHTML:5\r\nEndHTML:99999\r\n")).Should().BeNull();
    }
}
