using System.Text;
using System.Text.RegularExpressions;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary><c>clipboard.base64Encode</c>: UTF-8 text → Base64.</summary>
public sealed class Base64EncodeTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.base64Encode";

    /// <inheritdoc />
    public override string Title => "Base64 encode";

    /// <inheritdoc />
    public override string Icon => "\uE8EC";

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(Convert.ToBase64String(Encoding.UTF8.GetBytes(input)));
}

/// <summary><c>clipboard.base64Decode</c>: Base64 (standard or URL-safe, padding optional) → UTF-8 text.</summary>
public sealed class Base64DecodeTransform : TextTransform
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <inheritdoc />
    public override string Id => "clipboard.base64Decode";

    /// <inheritdoc />
    public override string Title => "Base64 decode";

    /// <inheritdoc />
    public override string Icon => "\uE8EC";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var normalized = new StringBuilder(input.Length + 2);
        foreach (var c in input)
        {
            if (!char.IsWhiteSpace(c))
            {
                normalized.Append(c switch { '-' => '+', '_' => '/', _ => c });
            }
        }

        while (normalized.Length % 4 != 0)
        {
            normalized.Append('=');
        }

        var buffer = new byte[normalized.Length];
        if (!Convert.TryFromBase64String(normalized.ToString(), buffer, out var written))
        {
            return TransformResult.Fail("The clipboard is not valid Base64.");
        }

        try
        {
            return TransformResult.Ok(StrictUtf8.GetString(buffer, 0, written));
        }
        catch (DecoderFallbackException)
        {
            return TransformResult.Fail("The Base64 data is binary, not text.");
        }
    }
}

/// <summary><c>clipboard.urlEncode</c>: percent-encodes text for use in a URL (RFC 3986).</summary>
public sealed class UrlEncodeTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.urlEncode";

    /// <inheritdoc />
    public override string Title => "URL encode";

    /// <inheritdoc />
    public override string Icon => "\uE71B";

    /// <inheritdoc />
    protected override TransformResult Apply(string input) => TransformResult.Ok(Uri.EscapeDataString(input));
}

/// <summary><c>clipboard.urlDecode</c>: decodes percent-encoding (and <c>+</c> as a space).</summary>
public sealed partial class UrlDecodeTransform : TextTransform
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <inheritdoc />
    public override string Id => "clipboard.urlDecode";

    /// <inheritdoc />
    public override string Title => "URL decode";

    /// <inheritdoc />
    public override string Icon => "\uE71B";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        if (BrokenEscape().IsMatch(input))
        {
            return TransformResult.Fail("The clipboard has an invalid %-escape.");
        }

        // Decode each run of %XX escapes as strict UTF-8; Uri.UnescapeDataString silently keeps invalid sequences.
        var output = new StringBuilder(input.Length);
        var bytes = new List<byte>();
        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] == '%')
            {
                bytes.Add(Convert.ToByte(input.Substring(i + 1, 2), 16));
                i += 2;
                continue;
            }

            if (!FlushBytes(bytes, output))
            {
                return TransformResult.Fail("The %-escapes are not valid UTF-8 text.");
            }

            output.Append(input[i] == '+' ? ' ' : input[i]);
        }

        return FlushBytes(bytes, output)
            ? TransformResult.Ok(output.ToString())
            : TransformResult.Fail("The %-escapes are not valid UTF-8 text.");
    }

    private static bool FlushBytes(List<byte> bytes, StringBuilder output)
    {
        if (bytes.Count == 0)
        {
            return true;
        }

        try
        {
            output.Append(StrictUtf8.GetString([.. bytes]));
            bytes.Clear();
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    [GeneratedRegex("%(?![0-9A-Fa-f]{2})")]
    private static partial Regex BrokenEscape();
}
