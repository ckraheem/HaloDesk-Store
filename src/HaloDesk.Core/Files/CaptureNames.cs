using System.Globalization;

namespace HaloDesk.Core.Files;

/// <summary>
/// Names saved screenshots: <c>HaloDesk 2026-10-22 143005.png</c>, then <c>HaloDesk 2026-10-22 143005 (2).png</c>, … when a name
/// is taken. Existing files are never overwritten.
/// </summary>
public static class CaptureNames
{
    /// <summary>The file name prefix.</summary>
    public const string Prefix = "HaloDesk";

    private const int MaxAttempts = 10_000;

    /// <summary>Builds the file name for <paramref name="attempt"/> (1 = no number).</summary>
    /// <param name="timestamp">When the screenshot was taken (local time).</param>
    /// <param name="extension">Extension, with or without the dot.</param>
    /// <param name="attempt">1 for the plain name, 2+ for numbered names.</param>
    /// <returns>A file name without a folder.</returns>
    public static string FileName(DateTime timestamp, string extension, int attempt = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        var stamp = timestamp.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture);
        var number = attempt == 1 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" ({attempt})");
        return $"{Prefix} {stamp}{number}{OutputPaths.NormalizeExtension(extension)}";
    }

    /// <summary>Returns the first free path in <paramref name="folder"/> according to <paramref name="exists"/>. Pure; used by tests.</summary>
    /// <param name="folder">Target folder.</param>
    /// <param name="timestamp">Capture time.</param>
    /// <param name="extension">Extension.</param>
    /// <param name="exists">Whether a path is taken.</param>
    /// <returns>A free path.</returns>
    public static string Next(string folder, DateTime timestamp, string extension, Func<string, bool> exists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(exists);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = Path.Combine(folder, FileName(timestamp, extension, attempt));
            if (!exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("No free screenshot file name.");
    }

    /// <summary>
    /// Creates <paramref name="folder"/> if needed, picks a free name and creates it as an empty file in one atomic step
    /// (<see cref="FileMode.CreateNew"/>). Delete it with <see cref="OutputPaths.Release"/> if writing fails.
    /// </summary>
    /// <param name="folder">Target folder.</param>
    /// <param name="timestamp">Capture time.</param>
    /// <param name="extension">Extension.</param>
    /// <returns>The reserved path (an empty file now exists there).</returns>
    public static string Reserve(string folder, DateTime timestamp, string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Directory.CreateDirectory(folder);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var candidate = Path.Combine(folder, FileName(timestamp, extension, attempt));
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

        throw new IOException("No free screenshot file name.");
    }

    /// <summary>
    /// Resolves the configured screenshot folder: environment variables are expanded and an empty value means
    /// <c>Pictures\HaloDesk</c>.
    /// </summary>
    /// <param name="configured">The <c>captureFolder</c> setting.</param>
    /// <param name="picturesFolder">The user's Pictures folder.</param>
    /// <returns>A full path.</returns>
    public static string ResolveFolder(string? configured, string picturesFolder)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return Path.Combine(picturesFolder, Prefix);
        }

        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured.Trim()));
    }
}
