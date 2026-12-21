using System.Text.RegularExpressions;

namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>
/// Fills a <c>sql.lookup</c> query template with copied values. Placeholders: <c>{value}</c> (one value: a number stays bare,
/// text is quoted), <c>{text}</c> (one value, always quoted) and <c>{values}</c> (every value as a list for <c>IN (...)</c>).
/// Quotes inside values are doubled, so a value can never end the literal it is placed in.
/// </summary>
public static class SqlLookupTemplate
{
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(200);

    /// <summary>Fills <paramref name="template"/> with the values in <paramref name="copied"/>.</summary>
    /// <param name="template">Query with placeholders.</param>
    /// <param name="copied">Copied text: one value, or several (one per line, as copied from a grid).</param>
    /// <param name="pattern">Optional regular expression every value must match, e.g. <c>^\d{6,10}$</c> for a customer number.</param>
    /// <returns>The query, or the reason it could not be filled.</returns>
    public static TransformResult Fill(string template, string copied, string? pattern = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(copied);
        var hasList = template.Contains("{values}", StringComparison.Ordinal);
        var hasSingle = template.Contains("{value}", StringComparison.Ordinal) || template.Contains("{text}", StringComparison.Ordinal);
        if (!hasList && !hasSingle)
        {
            return TransformResult.Fail("The query has no {value}, {text} or {values} placeholder.");
        }

        var values = SqlValues.Parse(copied);
        if (values.Count == 0)
        {
            return TransformResult.Fail("Select or copy a value first.");
        }

        if (hasSingle && !hasList && values.Count > 1)
        {
            return TransformResult.Fail($"Select one value (found {values.Count}).");
        }

        if (!string.IsNullOrWhiteSpace(pattern))
        {
            try
            {
                var regex = new Regex(pattern, RegexOptions.CultureInvariant, PatternTimeout);
                if (values.Any(v => !regex.IsMatch(v)))
                {
                    return TransformResult.Fail(values.Count == 1
                        ? "The selection doesn't look like the expected value."
                        : "Some selected values don't look like the expected value.");
                }
            }
            catch (ArgumentException)
            {
                return TransformResult.Fail("The slice's \"pattern\" is not a valid regular expression.");
            }
            catch (RegexMatchTimeoutException)
            {
                return TransformResult.Fail("The slice's \"pattern\" took too long to check.");
            }
        }

        var first = values[0];
        var single = SqlValues.AllNumbers([first]) ? first : SqlValues.Quote(first);
        return TransformResult.Ok(template
            .Replace("{values}", SqlValues.List(values), StringComparison.Ordinal)
            .Replace("{value}", single, StringComparison.Ordinal)
            .Replace("{text}", SqlValues.Quote(first), StringComparison.Ordinal));
    }
}
