using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using HaloDesk.Core.Presets;

namespace HaloDesk.Core.Config;

/// <summary>Parses, validates and writes <c>presets.json</c> (conversion presets and watch folders). Comments and trailing commas are allowed.</summary>
public static partial class PresetsParser
{
    /// <summary>File name of the presets config.</summary>
    public const string FileName = "presets.json";

    /// <summary>Longest preset name, so it fits on a ring slice.</summary>
    public const int MaxNameLength = 40;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "photo (Web JPG)", not "("
    };

    /// <summary>Parses and validates <c>presets.json</c>.</summary>
    /// <param name="json">File contents.</param>
    /// <returns>The presets, or the errors found.</returns>
    public static ConfigResult<PresetsDocument> Parse(string json)
    {
        PresetsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<PresetsDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            return ConfigResult.Fail<PresetsDocument>(ConfigParser.FromJsonException(FileName, ex));
        }

        if (document is null)
        {
            return ConfigResult.Fail<PresetsDocument>(new ConfigError(FileName, "The file must contain a JSON object."));
        }

        var errors = Validate(document);
        return errors.Count == 0 ? ConfigResult.Ok(document) : new ConfigResult<PresetsDocument>(null, errors);
    }

    /// <summary>Writes <paramref name="document"/> as JSON (no comments); unset values are left out.</summary>
    /// <param name="document">Presets.</param>
    /// <returns>JSON text.</returns>
    public static string Serialize(PresetsDocument document) => JsonSerializer.Serialize(document, Options);

    /// <summary>Checks presets and watch folders the same way loading does (used by the Settings window before saving).</summary>
    /// <param name="document">Presets.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<ConfigError> Validate(PresetsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var errors = new List<ConfigError>();
        void Error(string message) => errors.Add(new ConfigError(FileName, message));

        if (document.Presets is null || document.WatchFolders is null)
        {
            Error("\"presets\" and \"watchFolders\" must be lists (use [] for none).");
            return errors;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < document.Presets.Count; i++)
        {
            var p = document.Presets[i];
            if (p is null)
            {
                Error($"Preset {i + 1} is empty.");
                continue;
            }

            var where = string.IsNullOrWhiteSpace(p.Name) ? $"Preset {i + 1}" : $"Preset \"{p.Name}\"";
            if (string.IsNullOrWhiteSpace(p.Name))
            {
                Error($"{where} needs a \"name\".");
            }
            else if (p.Name.Trim().Length > MaxNameLength || p.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                Error($"{where}: the name must be at most {MaxNameLength} characters, without \\ / : * ? \" < > |.");
            }
            else if (!names.Add(p.Name.Trim()))
            {
                Error($"{where} appears twice; preset names must be unique.");
            }

            if (PresetFormats.Normalize(p.Format) is null)
            {
                Error($"{where}: \"format\" must be one of {string.Join(", ", PresetFormats.All)}, not \"{p.Format}\".");
            }

            if (p.Quality is < 1 or > 100)
            {
                Error($"{where}: \"quality\" must be between 1 and 100.");
            }

            if (p.MaxWidth is < 1 or > 20_000 || p.MaxHeight is < 1 or > 20_000)
            {
                Error($"{where}: \"maxWidth\" and \"maxHeight\" must be between 1 and 20000 pixels.");
            }

            if (p.Dpi is < 1 or > 2400)
            {
                Error($"{where}: \"dpi\" must be between 1 and 2400.");
            }

            if (p.Background is not null && !HexColor().IsMatch(p.Background.Trim()))
            {
                Error($"{where}: \"background\" must be a color like \"#FFFFFF\", not \"{p.Background}\".");
            }

            if (!string.IsNullOrWhiteSpace(p.OutputFolder) && !IsOutputFolder(p.OutputFolder))
            {
                Error($"{where}: \"outputFolder\" must be a folder name such as \"converted\" or a full path, not \"{p.OutputFolder}\".");
            }

            if (!string.IsNullOrWhiteSpace(p.FileName))
            {
                var unknown = PresetNaming.UnknownTokens(p.FileName);
                if (unknown.Count > 0)
                {
                    Error($"{where}: \"fileName\" uses {string.Join(", ", unknown)}; the tokens are {string.Join(", ", PresetNaming.Tokens)}.");
                }
                else if (p.FileName.Length > 120 || ContainsInvalidNameChars(p.FileName))
                {
                    Error($"{where}: \"fileName\" must be at most 120 characters, without \\ / : * ? \" < > |.");
                }
            }
        }

        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < document.WatchFolders.Count; i++)
        {
            var w = document.WatchFolders[i];
            if (w is null)
            {
                Error($"Watch folder {i + 1} is empty.");
                continue;
            }

            var where = string.IsNullOrWhiteSpace(w.Folder) ? $"Watch folder {i + 1}" : $"Watch folder \"{w.Folder}\"";
            if (string.IsNullOrWhiteSpace(w.Folder) || !ConfigParser.IsAbsoluteFolder(w.Folder))
            {
                Error($"{where}: \"folder\" must be a full path, for example %USERPROFILE%\\Pictures\\Inbox.");
            }
            else if (!folders.Add(Full(w.Folder)))
            {
                Error($"{where} appears twice.");
            }

            var preset = document.Find(w.Preset);
            if (preset is null)
            {
                Error($"{where}: there is no preset named \"{w.Preset}\".");
            }
            else if (!string.IsNullOrWhiteSpace(w.Folder) && ConfigParser.IsAbsoluteFolder(w.Folder)
                     && !string.IsNullOrWhiteSpace(preset.OutputFolder) && ConfigParser.IsAbsoluteFolder(preset.OutputFolder)
                     && string.Equals(Full(preset.OutputFolder), Full(w.Folder), StringComparison.OrdinalIgnoreCase))
            {
                Error($"{where}: preset \"{preset.Name}\" writes into the watched folder itself, which would convert its own output. Use a subfolder.");
            }

            if (!string.IsNullOrWhiteSpace(w.MoveOriginalsTo) && !IsPlainFolderName(w.MoveOriginalsTo))
            {
                Error($"{where}: \"moveOriginalsTo\" must be a folder name such as \"originals\", not a path.");
            }
        }

        return errors;
    }

    private static string Full(string folder) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Trim())));

    private static bool IsOutputFolder(string folder)
    {
        var expanded = Environment.ExpandEnvironmentVariables(folder.Trim());
        if (Path.IsPathFullyQualified(expanded))
        {
            return expanded.IndexOfAny(Path.GetInvalidPathChars()) < 0;
        }

        // Relative: one or more folder names below the source's folder, never above it.
        return !Path.IsPathRooted(expanded)
            && expanded.Split('\\', '/').All(IsPlainFolderName);
    }

    private static bool IsPlainFolderName(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length > 0 && trimmed is not "." and not ".." && trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    private static bool ContainsInvalidNameChars(string pattern)
    {
        var withoutTokens = pattern;
        foreach (var token in PresetNaming.Tokens)
        {
            withoutTokens = withoutTokens.Replace(token, "x", StringComparison.OrdinalIgnoreCase);
        }

        return withoutTokens.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;
    }

    [GeneratedRegex("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexColor();
}
