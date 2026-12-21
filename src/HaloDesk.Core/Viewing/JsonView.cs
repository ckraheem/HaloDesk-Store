using System.Globalization;
using System.Text;
using System.Text.Json;

namespace HaloDesk.Core.Viewing;

/// <summary>Renders JSON as a collapsible tree (HTML <c>details</c> elements, no script).</summary>
internal static class JsonView
{
    /// <summary>Levels below this depth start expanded.</summary>
    private const int OpenDepth = 3;

    /// <summary>Renders <paramref name="json"/>, or returns <see langword="null"/> if it is not valid JSON.</summary>
    /// <param name="json">JSON text.</param>
    /// <returns>HTML, or <see langword="null"/>.</returns>
    public static string? Render(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 256 });
            var sb = new StringBuilder(json.Length * 3);
            sb.Append("<div class=\"tree\">");
            Node(sb, null, document.RootElement, 0, last: true);
            return sb.Append("</div>").ToString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Node(StringBuilder sb, string? name, JsonElement value, int depth, bool last)
    {
        var key = name is null ? string.Empty : $"<span class=\"k\">{ViewerPage.Encode(JsonSerializer.Serialize(name, JsonOptions))}</span>: ";
        var comma = last ? string.Empty : ",";
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
            case JsonValueKind.Array:
                var isObject = value.ValueKind == JsonValueKind.Object;
                var count = isObject ? value.EnumerateObject().Count() : value.GetArrayLength();
                var (open, close) = isObject ? ("{", "}") : ("[", "]");
                if (count == 0)
                {
                    sb.Append("<div class=\"leaf\">").Append(key).Append(open).Append(close).Append(comma).Append("</div>");
                    return;
                }

                sb.Append(depth < OpenDepth ? "<details open>" : "<details>");
                sb.Append("<summary>").Append(key).Append(open)
                    .Append(" <span class=\"c\">").Append(ViewerPage.Count(count, isObject ? "key" : "item")).Append("</span></summary>");
                sb.Append("<div class=\"in\">");
                var i = 0;
                if (isObject)
                {
                    foreach (var property in value.EnumerateObject())
                    {
                        Node(sb, property.Name, property.Value, depth + 1, ++i == count);
                    }
                }
                else
                {
                    foreach (var item in value.EnumerateArray())
                    {
                        Node(sb, null, item, depth + 1, ++i == count);
                    }
                }

                sb.Append("</div>").Append(close).Append(comma).Append("</details>");
                return;

            default:
                var css = value.ValueKind switch
                {
                    JsonValueKind.String => "s",
                    JsonValueKind.Number => "n",
                    _ => "l",
                };
                var raw = value.ValueKind == JsonValueKind.Number
                    ? value.GetRawText()
                    : value.ValueKind == JsonValueKind.String
                        ? JsonSerializer.Serialize(value.GetString(), JsonOptions)
                        : value.GetRawText().ToLower(CultureInfo.InvariantCulture);
                sb.Append("<div class=\"leaf\">").Append(key)
                    .Append("<span class=\"").Append(css).Append("\">").Append(ViewerPage.Encode(raw)).Append("</span>")
                    .Append(comma).Append("</div>");
                return;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
