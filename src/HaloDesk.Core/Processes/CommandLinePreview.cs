using System.Text;

namespace HaloDesk.Core.Processes;

/// <summary>
/// Formats a program and its argument list the way Windows will see it, for the confirm bubble only. Processes are always
/// started with an argument list; this string is never executed.
/// </summary>
public static class CommandLinePreview
{
    /// <summary>Formats <paramref name="fileName"/> and <paramref name="arguments"/> as one command line.</summary>
    /// <param name="fileName">Program.</param>
    /// <param name="arguments">Arguments.</param>
    /// <returns>For example <c>git pull --ff-only</c> or <c>appcmd recycle apppool "/apppool.name:My Pool"</c>.</returns>
    public static string Format(string fileName, IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(arguments);
        var builder = new StringBuilder();
        Append(builder, fileName);
        foreach (var argument in arguments)
        {
            builder.Append(' ');
            Append(builder, argument);
        }

        return builder.ToString();
    }

    /// <summary>Quotes one argument with the rules <c>CommandLineToArgvW</c> and the C runtime use (as .NET's ArgumentList does).</summary>
    /// <param name="builder">Destination.</param>
    /// <param name="argument">Argument.</param>
    private static void Append(StringBuilder builder, string argument)
    {
        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '\n', '\v', '"']) < 0)
        {
            builder.Append(argument);
            return;
        }

        builder.Append('"');
        var backslashes = 0;
        foreach (var c in argument)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                // Backslashes before a quote are doubled, and the quote itself is escaped.
                builder.Append('\\', (backslashes * 2) + 1);
            }
            else
            {
                builder.Append('\\', backslashes);
            }

            builder.Append(c);
            backslashes = 0;
        }

        // Backslashes before the closing quote are doubled so they do not escape it.
        builder.Append('\\', backslashes * 2);
        builder.Append('"');
    }
}
