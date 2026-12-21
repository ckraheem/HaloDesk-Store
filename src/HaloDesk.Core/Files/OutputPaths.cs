using System.Globalization;

namespace HaloDesk.Core.Files;

/// <summary>
/// Names conversion outputs so a source is never overwritten (AGENTS.md §7): <c>photo.webp</c> → <c>photo (converted).png</c>,
/// then <c>photo (converted 2).png</c>, <c>photo (converted 3).png</c>, … when a name is taken.
/// </summary>
public static class OutputPaths
{
    /// <summary>The default suffix.</summary>
    public const string DefaultSuffix = "converted";

    private const int MaxAttempts = 10_000;

    /// <summary>Builds the candidate name for <paramref name="attempt"/> (1 = no number).</summary>
    /// <param name="source">Source file path.</param>
    /// <param name="extension">Output extension, with or without the dot.</param>
    /// <param name="suffix">Text in parentheses, e.g. <c>converted</c> or <c>page 3</c>.</param>
    /// <param name="attempt">1 for the plain name, 2+ for numbered names.</param>
    /// <returns>The candidate path, next to the source.</returns>
    public static string Candidate(string source, string extension, string suffix, int attempt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        var directory = Path.GetDirectoryName(source) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(source);
        var ext = NormalizeExtension(extension);
        var label = attempt == 1 ? suffix : string.Create(CultureInfo.InvariantCulture, $"{suffix} {attempt}");
        return Path.Combine(directory, $"{name} ({label}){ext}");
    }

    /// <summary>Returns the first free candidate according to <paramref name="exists"/>. Pure; used by tests and by <see cref="Reserve"/>.</summary>
    /// <param name="source">Source file path.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="suffix">Suffix text.</param>
    /// <param name="exists">Whether a path is taken.</param>
    /// <returns>A free path that is never the source.</returns>
    public static string Next(string source, string extension, string suffix, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = Candidate(source, extension, suffix, attempt);
            if (!PathsEqual(candidate, source) && !exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"No free output name for {Path.GetFileName(source)}.");
    }

    /// <summary>
    /// Picks a free name and creates it as an empty file in one atomic step (<see cref="FileMode.CreateNew"/>), so parallel
    /// conversions can never pick the same name or overwrite anything. Delete the file if the conversion fails.
    /// </summary>
    /// <param name="source">Source file path.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="suffix">Suffix text.</param>
    /// <returns>The reserved path (an empty file now exists there).</returns>
    public static string Reserve(string source, string extension, string suffix = DefaultSuffix)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = Candidate(source, extension, suffix, attempt);
            if (PathsEqual(candidate, source))
            {
                continue;
            }

            try
            {
                using (new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                }

                return candidate;
            }
            catch (IOException) when (File.Exists(candidate) || Directory.Exists(candidate))
            {
                // Taken (possibly by a parallel conversion a moment ago); try the next number.
            }
        }

        throw new IOException($"No free output name for {Path.GetFileName(source)}.");
    }

    /// <summary>
    /// Builds the candidate for a chosen name: <paramref name="baseName"/> for attempt 1, then <c>photo (Web JPG 2)</c> when the
    /// name ends in parentheses, otherwise <c>photo (2)</c>.
    /// </summary>
    /// <param name="directory">Output folder.</param>
    /// <param name="baseName">File name without extension.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="attempt">1 for the plain name, 2+ for numbered names.</param>
    /// <returns>The candidate path.</returns>
    public static string NamedCandidate(string directory, string baseName, string extension, int attempt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseName);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        var n = attempt.ToString(CultureInfo.InvariantCulture);
        var name = attempt == 1 ? baseName
            : baseName.EndsWith(')') && baseName.Contains('(', StringComparison.Ordinal) ? $"{baseName[..^1]} {n})"
            : $"{baseName} ({n})";
        return Path.Combine(directory, name + NormalizeExtension(extension));
    }

    /// <summary>Returns the first free <see cref="NamedCandidate"/> that is not <paramref name="source"/>. Pure; used by tests.</summary>
    /// <param name="directory">Output folder.</param>
    /// <param name="baseName">File name without extension.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="source">The source, which is never returned.</param>
    /// <param name="exists">Whether a path is taken.</param>
    /// <returns>A free path.</returns>
    public static string NextNamed(string directory, string baseName, string extension, string source, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = NamedCandidate(directory, baseName, extension, attempt);
            if (!PathsEqual(candidate, source) && !exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"No free output name for {baseName}.");
    }

    /// <summary>
    /// Like <see cref="Reserve"/> for a chosen folder and name (presets): creates the folder if needed and the first free
    /// <see cref="NamedCandidate"/> as an empty file in one atomic step. Never returns <paramref name="source"/>.
    /// </summary>
    /// <param name="directory">Output folder.</param>
    /// <param name="baseName">File name without extension.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="source">The source file.</param>
    /// <returns>The reserved path (an empty file now exists there).</returns>
    public static string ReserveNamed(string directory, string baseName, string extension, string source)
    {
        Directory.CreateDirectory(directory);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = NamedCandidate(directory, baseName, extension, attempt);
            if (PathsEqual(candidate, source))
            {
                continue;
            }

            try
            {
                using (new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                }

                return candidate;
            }
            catch (IOException) when (File.Exists(candidate) || Directory.Exists(candidate))
            {
                // Taken; try the next number.
            }
        }

        throw new IOException($"No free output name for {baseName}.");
    }

    /// <summary>Deletes a reserved output after a failed or cancelled conversion. Never throws.</summary>
    /// <param name="path">Reserved path.</param>
    public static void Release(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a locked partial file is left for the user to remove.
        }
    }

    /// <summary>Normalizes an extension to lower case with a leading dot.</summary>
    /// <param name="extension">Extension such as <c>PNG</c> or <c>.png</c>.</param>
    /// <returns>For example <c>.png</c>.</returns>
    public static string NormalizeExtension(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        var trimmed = extension.Trim().ToLowerInvariant();
        return trimmed[0] == '.' ? trimmed : "." + trimmed;
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
