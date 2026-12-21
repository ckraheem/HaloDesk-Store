using System.Globalization;

namespace HaloDesk.Core.Actions;

/// <summary>Helpers for reading action arguments from a ring definition.</summary>
public static class ActionArgs
{
    /// <summary>Prefix for positional command-line arguments: <c>arg1</c>, <c>arg2</c>, \u...</summary>
    public const string ArgumentPrefix = "arg";

    /// <summary>Gets a non-blank argument value, or <see langword="null"/>.</summary>
    /// <param name="args">Arguments.</param>
    /// <param name="key">Argument name.</param>
    /// <returns>The value, or <see langword="null"/> if missing or blank.</returns>
    public static string? Get(IReadOnlyDictionary<string, string> args, string key)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    /// <summary>
    /// Reads positional arguments <c>arg1</c>, <c>arg2</c>, \u... in order, stopping at the first gap.
    /// Each entry is passed to the child process as one argument; nothing is concatenated into a command string.
    /// </summary>
    /// <param name="args">Arguments.</param>
    /// <returns>The positional arguments.</returns>
    public static IReadOnlyList<string> GetPositional(IReadOnlyDictionary<string, string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var list = new List<string>();
        for (var i = 1; args.TryGetValue(ArgumentPrefix + i.ToString(CultureInfo.InvariantCulture), out var value); i++)
        {
            list.Add(value);
        }

        return list;
    }
}
