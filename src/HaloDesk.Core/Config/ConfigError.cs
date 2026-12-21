using System.Globalization;

namespace HaloDesk.Core.Config;

/// <summary>A problem found while loading a config file.</summary>
/// <param name="File">File name, e.g. <c>rings.json</c>.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Line">1-based line, when known.</param>
/// <param name="Column">1-based column, when known.</param>
public sealed record ConfigError(string File, string Message, int? Line = null, int? Column = null)
{
    /// <inheritdoc />
    public override string ToString() => Line is null
        ? $"{File}: {Message}"
        : string.Create(CultureInfo.InvariantCulture, $"{File} line {Line}, column {Column}: {Message}");
}

/// <summary>The outcome of parsing a config file.</summary>
/// <typeparam name="T">Config type.</typeparam>
/// <param name="Value">The parsed value, or <see langword="null"/> on error.</param>
/// <param name="Errors">Every problem found; empty on success.</param>
public sealed record ConfigResult<T>(T? Value, IReadOnlyList<ConfigError> Errors)
    where T : class
{
    /// <summary>Gets a value indicating whether parsing succeeded.</summary>
    public bool IsSuccess => Value is not null && Errors.Count == 0;
}

/// <summary>Factory methods for <see cref="ConfigResult{T}"/>.</summary>
public static class ConfigResult
{
    /// <summary>Creates a successful result.</summary>
    /// <typeparam name="T">Config type.</typeparam>
    /// <param name="value">Value.</param>
    /// <returns>The result.</returns>
    public static ConfigResult<T> Ok<T>(T value)
        where T : class => new(value, []);

    /// <summary>Creates a failed result.</summary>
    /// <typeparam name="T">Config type.</typeparam>
    /// <param name="errors">Errors.</param>
    /// <returns>The result.</returns>
    public static ConfigResult<T> Fail<T>(params ConfigError[] errors)
        where T : class => new(null, errors);
}
