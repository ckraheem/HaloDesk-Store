using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>
/// <c>clipboard.unixTime</c>: a Unix timestamp (seconds, or milliseconds when it has 12 or more digits) becomes a local date and
/// time with its offset, <c>2026-10-28 14:03:12 +04:00</c>; a date becomes Unix seconds. Dates without an offset are read as
/// local time.
/// </summary>
public sealed class UnixTimeTransform : TextTransform
{
    private readonly TimeZoneInfo _zone;

    /// <summary>Initializes a new instance of the <see cref="UnixTimeTransform"/> class for the local time zone.</summary>
    public UnixTimeTransform()
        : this(TimeZoneInfo.Local)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UnixTimeTransform"/> class.</summary>
    /// <param name="zone">Time zone for the output (tests pass a fixed one).</param>
    public UnixTimeTransform(TimeZoneInfo zone) => _zone = zone;

    /// <inheritdoc />
    public override string Id => "clipboard.unixTime";

    /// <inheritdoc />
    public override string Title => "Unix time ↔ date";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var text = input.Trim().Trim('"');
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
        {
            var digits = text.TrimStart('-').Length;
            try
            {
                var instant = digits >= 12 ? DateTimeOffset.FromUnixTimeMilliseconds(number) : DateTimeOffset.FromUnixTimeSeconds(number);
                return TransformResult.Ok(TimeText.Local(instant, _zone));
            }
            catch (ArgumentOutOfRangeException)
            {
                return TransformResult.Fail("That number is too large to be a timestamp.");
            }
        }

        if (TryParseDate(text, out var date))
        {
            return TransformResult.Ok(date.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        }

        return TransformResult.Fail("Copy a Unix timestamp (e.g. 1761645792) or a date (e.g. 2026-10-28 14:03).");
    }

    private bool TryParseDate(string text, out DateTimeOffset date)
    {
        foreach (var culture in new[] { CultureInfo.InvariantCulture, CultureInfo.CurrentCulture })
        {
            if (DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind, out var parsed))
            {
                date = parsed.Kind switch
                {
                    DateTimeKind.Utc => new DateTimeOffset(parsed, TimeSpan.Zero),
                    DateTimeKind.Local => new DateTimeOffset(parsed.ToUniversalTime(), TimeSpan.Zero),
                    _ => new DateTimeOffset(parsed, _zone.GetUtcOffset(parsed)),
                };
                return true;
            }
        }

        date = default;
        return false;
    }
}

/// <summary>
/// <c>clipboard.jwtDecode</c>: shows the header and claims of a JSON Web Token as formatted JSON, with <c>exp</c>, <c>iat</c>
/// and <c>nbf</c> as local times. The signature is <b>not</b> verified, and the token never leaves the machine or the log.
/// </summary>
public sealed class JwtDecodeTransform : TextTransform
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly TimeZoneInfo _zone;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="JwtDecodeTransform"/> class for the local time zone.</summary>
    public JwtDecodeTransform()
        : this(TimeZoneInfo.Local, TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="JwtDecodeTransform"/> class.</summary>
    /// <param name="zone">Time zone for the times.</param>
    /// <param name="time">Clock, to mark expired tokens.</param>
    public JwtDecodeTransform(TimeZoneInfo zone, TimeProvider time)
    {
        _zone = zone;
        _time = time;
    }

    /// <inheritdoc />
    public override string Id => "clipboard.jwtDecode";

    /// <inheritdoc />
    public override string Title => "Decode JWT";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var token = input.Trim();
        if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            token = token[7..].Trim();
        }

        var parts = token.Split('.');
        if (parts.Length is < 2 or > 3)
        {
            return TransformResult.Fail("The clipboard is not a JWT (expected header.payload.signature).");
        }

        var header = DecodePart(parts[0]);
        var payload = DecodePart(parts[1]);
        if (header is not JsonObject || payload is null)
        {
            return TransformResult.Fail("The clipboard is not a JWT (its parts are not Base64URL JSON).");
        }

        var result = new JsonObject
        {
            ["header"] = header,
            ["payload"] = payload,
        };

        if (payload is JsonObject claims)
        {
            var times = new JsonObject();
            var now = _time.GetUtcNow();
            foreach (var claim in new[] { "exp", "iat", "nbf" })
            {
                if (claims[claim] is JsonValue value && value.TryGetValue<long>(out var seconds) && seconds is > 0 and < 253_402_300_800)
                {
                    var at = DateTimeOffset.FromUnixTimeSeconds(seconds);
                    var note = claim == "exp" && at < now ? " (expired)" : claim == "nbf" && at > now ? " (not valid yet)" : string.Empty;
                    times[claim] = TimeText.Local(at, _zone) + note;
                }
            }

            if (times.Count > 0)
            {
                result["times"] = times;
            }
        }

        result["signature"] = parts.Length == 3 && parts[2].Length > 0 ? "present, not verified" : "none";
        return TransformResult.Ok(result.ToJsonString(WriteOptions));
    }

    private static JsonNode? DecodePart(string part)
    {
        var base64 = new StringBuilder(part.Trim()).Replace('-', '+').Replace('_', '/');
        while (base64.Length % 4 != 0)
        {
            base64.Append('=');
        }

        var buffer = new byte[base64.Length];
        if (!Convert.TryFromBase64String(base64.ToString(), buffer, out var written))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(buffer.AsSpan(0, written));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Formats instants for the time transforms.</summary>
internal static class TimeText
{
    /// <summary>Formats <paramref name="instant"/> in <paramref name="zone"/>: <c>2026-10-28 14:03:12 +04:00</c>.</summary>
    /// <param name="instant">The instant.</param>
    /// <param name="zone">Time zone.</param>
    /// <returns>The text.</returns>
    public static string Local(DateTimeOffset instant, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(instant, zone).ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
}
