using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HaloDesk.Core.Input;
using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Config;

/// <summary>Parses and validates <c>rings.json</c> and <c>settings.json</c>. Comments and trailing commas are allowed.</summary>
public static class ConfigParser
{
    /// <summary>File name of the rings config.</summary>
    public const string RingsFileName = "rings.json";

    /// <summary>File name of the settings config.</summary>
    public const string SettingsFileName = "settings.json";

    private const int MaxDepth = 3;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new(Options)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    // settings.json is meant for hand editing: write "Ctrl+Alt+Space", not "Ctrl+Alt+Space".
    private static readonly JsonSerializerOptions SettingsWriteOptions = new(Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonNodeOptions NodeOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonDocumentOptions DocumentOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Parses and validates <c>rings.json</c>.</summary>
    /// <param name="json">File contents.</param>
    /// <returns>The document, or the errors found.</returns>
    public static ConfigResult<RingsDocument> ParseRings(string json)
    {
        RingsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<RingsDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            return ConfigResult.Fail<RingsDocument>(FromJsonException(RingsFileName, ex));
        }

        if (document?.Rings is null)
        {
            return ConfigResult.Fail<RingsDocument>(new ConfigError(RingsFileName, "The file must contain a \"rings\" array."));
        }

        var errors = ValidateRings(document);
        return errors.Count == 0 ? ConfigResult.Ok(document) : new ConfigResult<RingsDocument>(null, errors);
    }

    /// <summary>
    /// Parses and validates <c>settings.json</c>. The Phase 1 layout with everything under a <c>HaloDesk</c> object is still accepted.
    /// </summary>
    /// <param name="json">File contents.</param>
    /// <returns>The settings, or the errors found.</returns>
    public static ConfigResult<AppSettings> ParseSettings(string json)
    {
        AppSettings? settings;
        try
        {
            var root = JsonNode.Parse(json, NodeOptions, DocumentOptions);
            if (root is JsonObject obj && obj.Count == 1 && obj["HaloDesk"] is JsonObject legacy)
            {
                root = legacy;
            }

            settings = root?.Deserialize<AppSettings>(Options);
        }
        catch (JsonException ex)
        {
            return ConfigResult.Fail<AppSettings>(FromJsonException(SettingsFileName, ex));
        }

        if (settings is null)
        {
            return ConfigResult.Fail<AppSettings>(new ConfigError(SettingsFileName, "The file must contain a JSON object."));
        }

        var errors = ValidateSettings(settings);
        return errors.Count == 0 ? ConfigResult.Ok(settings) : new ConfigResult<AppSettings>(null, errors);
    }

    /// <summary>Checks settings the same way loading <c>settings.json</c> does (used by the Settings window before saving).</summary>
    /// <param name="settings">Settings.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<ConfigError> ValidateSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new List<ConfigError>();
        if (!HotkeyGesture.TryParse(settings.Hotkey, out _))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"hotkey\": \"{settings.Hotkey}\" is not a valid hotkey (example: \"Alt+1\")."));
        }

        if (!string.IsNullOrWhiteSpace(settings.ClipboardHotkey) && !HotkeyGesture.TryParse(settings.ClipboardHotkey, out _))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"clipboardHotkey\": \"{settings.ClipboardHotkey}\" is not a valid hotkey (use \"\" to turn it off)."));
        }

        if (!string.IsNullOrWhiteSpace(settings.CaptureHotkey) && !HotkeyGesture.TryParse(settings.CaptureHotkey, out _))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"captureHotkey\": \"{settings.CaptureHotkey}\" is not a valid hotkey (use \"\" to turn it off)."));
        }

        // Windows gives a combination to one registration only, so two features cannot share one.
        var used = new Dictionary<HotkeyGesture, string>();
        foreach (var (key, label, value) in new[]
                 {
                     ("hotkey", "the ring", settings.Hotkey),
                     ("clipboardHotkey", "the Clipboard ring", settings.ClipboardHotkey),
                     ("captureHotkey", "the region screenshot", settings.CaptureHotkey),
                 })
        {
            if (!HotkeyGesture.TryParse(value, out var gesture))
            {
                continue;
            }

            if (used.TryGetValue(gesture, out var owner))
            {
                errors.Add(new ConfigError(SettingsFileName, $"\"{key}\": {gesture} already opens {owner}. Pick another combination."));
            }
            else
            {
                used[gesture] = label;
            }
        }

        if (!string.IsNullOrWhiteSpace(settings.ProjectFolder) && !IsAbsoluteFolder(settings.ProjectFolder))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"projectFolder\": \"{settings.ProjectFolder}\" must be a full path, for example %USERPROFILE%\\source\\repos\\MyApp (or \"\" for none)."));
        }

        foreach (var root in settings.ProjectRoots.Where(r => !IsAbsoluteFolder(r)))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"projectRoots\": \"{root}\" must be a full path, for example F:\\source or %USERPROFILE%\\source\\repos."));
        }

        if (!string.IsNullOrWhiteSpace(settings.CaptureFolder) && !IsAbsoluteFolder(settings.CaptureFolder))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"captureFolder\": \"{settings.CaptureFolder}\" must be a full path, for example %USERPROFILE%\\Pictures\\Screenshots (or \"\" for Pictures\\HaloDesk)."));
        }

        if (settings.FocusMinutes is < 1 or > 180)
        {
            errors.Add(new ConfigError(SettingsFileName, "\"focusMinutes\" must be between 1 and 180."));
        }

        if (settings.BreakMinutes is < 0 or > 60)
        {
            errors.Add(new ConfigError(SettingsFileName, "\"breakMinutes\" must be between 0 and 60."));
        }

        if (settings.ClipboardHistoryLimit is < 1 or > 10_000)
        {
            errors.Add(new ConfigError(SettingsFileName, "\"clipboardHistoryLimit\" must be between 1 and 10000."));
        }

        if (settings.JpegQuality is < 1 or > 100)
        {
            errors.Add(new ConfigError(SettingsFileName, "\"jpegQuality\" must be between 1 and 100."));
        }

        if (settings.ClipboardHistoryDays is < 1 or > 3650)
        {
            errors.Add(new ConfigError(SettingsFileName, "\"clipboardHistoryDays\" must be between 1 and 3650."));
        }

        if (settings.Theme is not ("System" or "Light" or "Dark"))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"theme\" must be \"System\", \"Light\" or \"Dark\", not \"{settings.Theme}\"."));
        }

        if (settings.AltRightClick is not (AltRightClicks.Off or AltRightClicks.Explorer or AltRightClicks.Everywhere))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"altRightClick\" must be \"Off\", \"Explorer\" or \"Everywhere\", not \"{settings.AltRightClick}\"."));
        }

        if (settings.MouseTrigger is not (MouseTriggers.Off or MouseTriggers.Middle))
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"mouseTrigger\" must be \"Off\" or \"Middle\", not \"{settings.MouseTrigger}\"."));
        }

        if (settings.ClipboardExcludedApps is null || settings.ClipboardExcludedApps.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add(new ConfigError(SettingsFileName, "\"clipboardExcludedApps\" must be a list of process names, such as [\"KeePass\"]."));
        }

        if (!string.IsNullOrWhiteSpace(settings.AiEndpoint) && Ai.AiChat.ChatUrl(settings.AiEndpoint) is null)
        {
            errors.Add(new ConfigError(SettingsFileName, $"\"aiEndpoint\": \"{settings.AiEndpoint}\" must be an https:// address, for example https://api.example.com/v1 (http:// only for localhost)."));
        }

        return errors;
    }

    /// <summary>Serializes settings as indented JSON.</summary>
    /// <param name="settings">Settings.</param>
    /// <returns>JSON text.</returns>
    public static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, SettingsWriteOptions);

    /// <summary>
    /// Serializes rings as indented JSON that <see cref="ParseRings"/> reads back to the same document. Defaults (priority 0,
    /// empty match lists, <c>allowMixedSelection: false</c>) and missing values are left out; icons are written as <c>\uXXXX</c>.
    /// </summary>
    /// <param name="document">Rings.</param>
    /// <returns>JSON text (no comments).</returns>
    public static string SerializeRings(RingsDocument document) => JsonSerializer.Serialize(document, WriteOptions);

    /// <summary>Checks rings the same way loading <c>rings.json</c> does (used by the ring editor before saving).</summary>
    /// <param name="document">Rings.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<ConfigError> Validate(RingsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ValidateRings(document, requireDefault: true);
    }

    /// <summary>
    /// Parses an exported rings file for import. It has the <c>rings.json</c> format, but it may hold any subset of rings, so the
    /// <c>default</c> ring is not required.
    /// </summary>
    /// <param name="json">File contents.</param>
    /// <returns>The rings, or the errors found.</returns>
    public static ConfigResult<RingsDocument> ParseRingsFragment(string json)
    {
        RingsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<RingsDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            return ConfigResult.Fail<RingsDocument>(FromJsonException(RingsFileName, ex));
        }

        if (document?.Rings is null || document.Rings.Count == 0)
        {
            return ConfigResult.Fail<RingsDocument>(new ConfigError(RingsFileName, "The file contains no rings."));
        }

        var errors = ValidateRings(document, requireDefault: false);
        return errors.Count == 0 ? ConfigResult.Ok(document) : new ConfigResult<RingsDocument>(null, errors);
    }

    private static List<ConfigError> ValidateRings(RingsDocument document, bool requireDefault = true)
    {
        var errors = new List<ConfigError>();
        void Error(string message) => errors.Add(new ConfigError(RingsFileName, message));

        if (document.Rings.Count == 0)
        {
            Error("\"rings\" is empty; at least the \"default\" ring is required.");
            return errors;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < document.Rings.Count; i++)
        {
            var ring = document.Rings[i];
            var where = string.Create(CultureInfo.InvariantCulture, $"rings[{i}]");
            if (ring is null)
            {
                Error($"{where} is null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(ring.Name))
            {
                Error($"{where} has no \"name\".");
            }
            else if (!names.Add(ring.Name))
            {
                Error($"{where}: the ring name \"{ring.Name}\" is used more than once.");
            }

            where = $"{where} \"{ring.Name}\"";
            ValidateItems(ring.Items, where, 1, Error);

            var needsNoMatch = string.Equals(ring.Name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ring.Name, RingDefinition.ClipboardName, StringComparison.OrdinalIgnoreCase);
            if (!needsNoMatch && ring.Match is null or { HasExtensions: false, HasProcesses: false })
            {
                Error($"{where} has no \"match\" rule (\"processes\" or \"extensions\"), so it would never be shown.");
            }
        }

        if (requireDefault && !names.Contains(RingDefinition.DefaultName))
        {
            Error("A ring named \"default\" is required; it is shown when no other ring matches.");
        }

        return errors;
    }

    private static void ValidateItems(IReadOnlyList<RingItem>? items, string where, int depth, Action<string> error)
    {
        if (items is null || items.Count == 0)
        {
            error($"{where} has no \"items\".");
            return;
        }

        // A provider entry fills several slots, so count slots rather than entries.
        var slots = items.Sum(item => item is { IsProvider: true } ? ProviderSlots(item) : 1);
        if (slots > RingDefinition.MaxItems)
        {
            error(string.Create(CultureInfo.InvariantCulture, $"{where} has {slots} items; at most {RingDefinition.MaxItems} are allowed."));
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var itemWhere = string.Create(CultureInfo.InvariantCulture, $"{where} items[{i}]");
            if (item is null)
            {
                error($"{itemWhere} is null.");
                continue;
            }

            var hasAction = !string.IsNullOrWhiteSpace(item.ActionId);
            var hasChildren = item.Items is not null;
            var hasProvider = item.IsProvider;
            if ((hasAction ? 1 : 0) + (hasChildren ? 1 : 0) + (hasProvider ? 1 : 0) != 1)
            {
                error($"{itemWhere} needs exactly one of \"actionId\", \"items\" or \"provider\".");
                continue;
            }

            if (hasProvider && item.Args?.TryGetValue("count", out var count) == true
                && (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n is < 1 or > RingDefinition.MaxItems))
            {
                error(string.Create(CultureInfo.InvariantCulture, $"{itemWhere}: provider \"count\" must be a number from 1 to {RingDefinition.MaxItems}."));
            }

            if (hasChildren)
            {
                if (depth >= MaxDepth)
                {
                    error(string.Create(CultureInfo.InvariantCulture, $"{itemWhere} nests too deep; at most {MaxDepth} levels are allowed."));
                    continue;
                }

                ValidateItems(item.Items, $"{itemWhere} \"{item.Title}\"", depth + 1, error);
            }
        }
    }

    internal static bool IsAbsoluteFolder(string folder)
    {
        var expanded = Environment.ExpandEnvironmentVariables(folder.Trim());
        return expanded.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathFullyQualified(expanded);
    }

    /// <summary>Gets how many slots a provider entry fills (its <c>count</c> argument, default 1).</summary>
    /// <param name="item">A provider entry.</param>
    /// <returns>The slot count, clamped to 1–8.</returns>
    public static int ProviderSlots(RingItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Args?.TryGetValue("count", out var count) == true
            && int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, 1, RingDefinition.MaxItems)
            : 1;
    }

    internal static ConfigError FromJsonException(string file, JsonException ex)
    {
        // JsonException messages end with "Path: \u... | LineNumber: \u... | BytePositionInLine: \u..."; keep only the first sentence.
        var message = ex.Message;
        var cut = message.IndexOf(" Path:", StringComparison.Ordinal);
        if (cut > 0)
        {
            message = message[..cut];
        }

        return new ConfigError(
            file,
            message.Trim(),
            ex.LineNumber is { } line ? (int)line + 1 : null,
            ex.BytePositionInLine is { } column ? (int)column + 1 : null);
    }
}
