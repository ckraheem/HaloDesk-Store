using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary><c>clipboard.upper</c>: UPPER CASE (current culture).</summary>
public sealed class UpperCaseTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.upper";

    /// <inheritdoc />
    public override string Title => "UPPER";

    /// <inheritdoc />
    public override string Icon => "\uE8D2";

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(input.ToUpper(CultureInfo.CurrentCulture));
}

/// <summary><c>clipboard.lower</c>: lower case (current culture).</summary>
public sealed class LowerCaseTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.lower";

    /// <inheritdoc />
    public override string Title => "lower";

    /// <inheritdoc />
    public override string Icon => "\uE8D2";

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(input.ToLower(CultureInfo.CurrentCulture));
}

/// <summary><c>clipboard.titleCase</c>: Title Case Every Word (current culture).</summary>
public sealed class TitleCaseTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.titleCase";

    /// <inheritdoc />
    public override string Title => "Title Case";

    /// <inheritdoc />
    public override string Icon => "\uE8D2";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        // ToTitleCase leaves ALL-CAPS words alone (treats them as acronyms), so lower-case first.
        var culture = CultureInfo.CurrentCulture;
        return TransformResult.Ok(culture.TextInfo.ToTitleCase(input.ToLower(culture)));
    }
}

/// <summary>
/// <c>clipboard.trimWhitespace</c>: trims every line, collapses runs of spaces and tabs to one space, and removes leading,
/// trailing and repeated blank lines. Keeps the input's line-ending style.
/// </summary>
public sealed partial class TrimWhitespaceTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.trimWhitespace";

    /// <inheritdoc />
    public override string Title => "Trim spaces";

    /// <inheritdoc />
    public override string Icon => "\uE75D";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var newline = input.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = input.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(line => SpacesOrTabs().Replace(line, " ").Trim());

        var output = new StringBuilder(input.Length);
        var pendingBlank = false;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                pendingBlank = output.Length > 0;
                continue;
            }

            if (output.Length > 0)
            {
                output.Append(newline);
                if (pendingBlank)
                {
                    output.Append(newline);
                }
            }

            output.Append(line);
            pendingBlank = false;
        }

        return TransformResult.Ok(output.ToString());
    }

    [GeneratedRegex("[ \\t\\u00A0]+")]
    private static partial Regex SpacesOrTabs();
}

/// <summary><c>clipboard.plainText</c>: re-pastes the clipboard as plain text, dropping formatting (HTML, RTF, images).</summary>
public sealed class PlainTextTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.plainText";

    /// <inheritdoc />
    public override string Title => "Plain text";

    /// <inheritdoc />
    public override string Icon => "\uE8E9";

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(input);
}

/// <summary><c>clipboard.newGuid</c>: a new random GUID such as <c>3f2504e0-4f89-11d3-9a0c-0305e82c3301</c>.</summary>
public sealed class NewGuidTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.newGuid";

    /// <inheritdoc />
    public override string Title => "New GUID";

    /// <inheritdoc />
    public override string Icon => "\uE8C9";

    /// <inheritdoc />
    public override bool RequiresInput => false;

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(Guid.NewGuid().ToString("D"));
}
