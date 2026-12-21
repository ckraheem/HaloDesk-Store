using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace HaloDesk.Core.Viewing;

/// <summary>Renders XML indented, with collapsible elements. DTDs are ignored and nothing external is ever resolved.</summary>
internal static class XmlView
{
    private const int OpenDepth = 4;

    /// <summary>Parses XML safely (no DTD processing, no external resolution).</summary>
    /// <param name="xml">XML text.</param>
    /// <param name="document">The document when parsing succeeded.</param>
    /// <returns><see langword="true"/> if it is well-formed XML.</returns>
    public static bool TryParse(string xml, out XDocument? document)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersFromEntities = 1024 };
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            document = XDocument.Load(reader);
            return document.Root is not null;
        }
        catch (XmlException)
        {
            document = null;
            return false;
        }
    }

    /// <summary>Renders <paramref name="xml"/>, or returns <see langword="null"/> if it is not well-formed.</summary>
    /// <param name="xml">XML text.</param>
    /// <returns>HTML, or <see langword="null"/>.</returns>
    public static string? Render(string xml)
    {
        if (!TryParse(xml, out var document) || document?.Root is null)
        {
            return null;
        }

        var sb = new StringBuilder(xml.Length * 3);
        sb.Append("<div class=\"xml\">");
        Element(sb, document.Root, 0);
        return sb.Append("</div>").ToString();
    }

    private static void Element(StringBuilder sb, XElement element, int depth)
    {
        var name = ViewerPage.Encode(element.Name.LocalName);
        var prefix = element.GetPrefixOfNamespace(element.Name.Namespace);
        if (!string.IsNullOrEmpty(prefix))
        {
            name = ViewerPage.Encode(prefix) + ":" + name;
        }

        var open = new StringBuilder();
        open.Append("<span class=\"t\">&lt;").Append(name).Append("</span>");
        foreach (var attribute in element.Attributes())
        {
            open.Append(" <span class=\"a\">").Append(ViewerPage.Encode(attribute.ToString().Split('=')[0])).Append("</span>=<span class=\"s\">\"")
                .Append(ViewerPage.Encode(attribute.Value)).Append("\"</span>");
        }

        var close = $"<span class=\"t\">&lt;/{name}&gt;</span>";
        var children = element.Nodes().Where(n => n is not XText text || !string.IsNullOrWhiteSpace(text.Value)).ToList();
        if (children.Count == 0)
        {
            sb.Append("<div class=\"leaf\">").Append(open).Append("<span class=\"t\"> /&gt;</span></div>");
            return;
        }

        if (children is [XText only])
        {
            sb.Append("<div class=\"leaf\">").Append(open).Append("<span class=\"t\">&gt;</span>")
                .Append(ViewerPage.Encode(only.Value.Trim())).Append(close).Append("</div>");
            return;
        }

        sb.Append(depth < OpenDepth ? "<details open>" : "<details>")
            .Append("<summary>").Append(open).Append("<span class=\"t\">&gt;</span></summary><div class=\"in\">");
        foreach (var node in children)
        {
            switch (node)
            {
                case XElement child:
                    Element(sb, child, depth + 1);
                    break;
                case XComment comment:
                    sb.Append("<div class=\"leaf c\">&lt;!--").Append(ViewerPage.Encode(comment.Value)).Append("--&gt;</div>");
                    break;
                case XCData cdata:
                    sb.Append("<div class=\"leaf\"><span class=\"c\">&lt;![CDATA[</span>").Append(ViewerPage.Encode(cdata.Value)).Append("<span class=\"c\">]]&gt;</span></div>");
                    break;
                case XText text:
                    sb.Append("<div class=\"leaf\">").Append(ViewerPage.Encode(text.Value.Trim())).Append("</div>");
                    break;
            }
        }

        sb.Append("</div>").Append(close).Append("</details>");
    }
}
