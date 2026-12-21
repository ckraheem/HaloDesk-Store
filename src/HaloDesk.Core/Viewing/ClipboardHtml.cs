using System.Globalization;
using System.Text;

namespace HaloDesk.Core.Viewing;

/// <summary>
/// Reads the Windows clipboard's <c>HTML Format</c> (CF_HTML): UTF-8 text that starts with a header such as
/// <c>Version:0.9 StartHTML:105 EndHTML:390 StartFragment:141 EndFragment:354</c>, where the numbers are byte offsets.
/// </summary>
public static class ClipboardHtml
{
    /// <summary>Gets the HTML document (or, without document offsets, the fragment) from CF_HTML bytes.</summary>
    /// <param name="data">The clipboard bytes, without the trailing NUL.</param>
    /// <returns>The HTML, or <see langword="null"/> if the header is missing or its offsets are wrong.</returns>
    public static string? Extract(ReadOnlySpan<byte> data)
    {
        // The header is ASCII and short; read just enough of it to find the offsets.
        var header = Encoding.ASCII.GetString(data[..Math.Min(data.Length, 512)]);
        var (start, end) = (Offset(header, "StartHTML:"), Offset(header, "EndHTML:"));
        if (start is null or < 0 || end is null || end <= start || end > data.Length)
        {
            (start, end) = (Offset(header, "StartFragment:"), Offset(header, "EndFragment:"));
        }

        if (start is not { } s || end is not { } e || s < 0 || e <= s || e > data.Length)
        {
            return null;
        }

        var html = Encoding.UTF8.GetString(data[s..e]);
        return html.Trim().Length == 0 ? null : html;
    }

    private static int? Offset(string header, string name)
    {
        var at = header.IndexOf(name, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return null;
        }

        at += name.Length;
        var stop = at;
        while (stop < header.Length && (char.IsDigit(header[stop]) || header[stop] == '-'))
        {
            stop++;
        }

        return int.TryParse(header.AsSpan(at, stop - at), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}
