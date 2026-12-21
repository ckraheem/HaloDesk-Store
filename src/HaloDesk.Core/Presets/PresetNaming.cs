using System.Globalization;
using System.Text.RegularExpressions;

namespace HaloDesk.Core.Presets;

/// <summary>
/// Where a preset puts its output and what it is called. File name tokens: <c>{name}</c> (the source name without extension),
/// <c>{preset}</c>, <c>{format}</c> (e.g. <c>JPG</c>) and <c>{date}</c> (<c>yyyy-MM-dd</c>). A taken name gets a number, so a
/// source is never overwritten (see <see cref="Files.OutputPaths.ReserveNamed"/>).
/// </summary>
public static partial class PresetNaming
{
    /// <summary>The file name used when a preset sets none.</summary>
    public const string DefaultPattern = "{name} ({preset})";

    /// <summary>The tokens a file name may use.</summary>
    public static readonly IReadOnlyList<string> Tokens = ["{name}", "{preset}", "{format}", "{date}"];

    /// <summary>Builds the output name (without extension) for <paramref name="source"/>.</summary>
    /// <param name="source">Source file path.</param>
    /// <param name="preset">Preset.</param>
    /// <param name="today">Date for <c>{date}</c>.</param>
    /// <returns>A file name with any character Windows does not allow replaced by <c>_</c>.</returns>
    public static string BaseName(string source, ConversionPreset preset, DateOnly today)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(preset);
        var pattern = string.IsNullOrWhiteSpace(preset.FileName) ? DefaultPattern : preset.FileName.Trim();
        var name = pattern
            .Replace("{name}", Path.GetFileNameWithoutExtension(source), StringComparison.OrdinalIgnoreCase)
            .Replace("{preset}", preset.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{format}", PresetFormats.Display(preset.Format), StringComparison.OrdinalIgnoreCase)
            .Replace("{date}", today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        name = name.Trim().TrimEnd('.');
        return name.Length == 0 ? Path.GetFileNameWithoutExtension(source) : name;
    }

    /// <summary>Resolves the output folder for <paramref name="source"/>.</summary>
    /// <param name="source">Source file path.</param>
    /// <param name="preset">Preset.</param>
    /// <param name="fallbackSubfolder">
    /// Folder name used when the preset sets no output folder (watch folders pass <c>converted</c>, so outputs never land in the
    /// watched folder); <see langword="null"/> means next to the source.
    /// </param>
    /// <returns>The full output folder path (it may not exist yet).</returns>
    public static string OutputDirectory(string source, ConversionPreset preset, string? fallbackSubfolder = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(preset);
        var sourceDirectory = Path.GetDirectoryName(Path.GetFullPath(source)) ?? string.Empty;
        var folder = string.IsNullOrWhiteSpace(preset.OutputFolder) ? fallbackSubfolder : preset.OutputFolder.Trim();
        if (string.IsNullOrWhiteSpace(folder))
        {
            return sourceDirectory;
        }

        var expanded = Environment.ExpandEnvironmentVariables(folder);
        return Path.IsPathFullyQualified(expanded) ? Path.GetFullPath(expanded) : Path.GetFullPath(Path.Combine(sourceDirectory, expanded));
    }

    /// <summary>Returns the tokens in <paramref name="pattern"/> that <see cref="Tokens"/> does not know.</summary>
    /// <param name="pattern">A file name pattern.</param>
    /// <returns>Unknown tokens such as <c>{size}</c>.</returns>
    public static IReadOnlyList<string> UnknownTokens(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return TokenPattern().Matches(pattern)
            .Select(m => m.Value)
            .Where(t => !Tokens.Contains(t, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex TokenPattern();
}
