using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>
/// Provides the <c>image.presets</c> slices: one <c>image.convert</c> slice per preset in <c>presets.json</c>, in file order,
/// with the preset's summary (<c>JPG 82% ≤1920</c>) as the subtitle.
/// </summary>
public sealed class PresetRingProvider : IRingItemProvider
{
    /// <summary>The provider id used in <c>rings.json</c>.</summary>
    public const string ProviderId = "image.presets";

    private const string PresetIcon = "";

    private readonly IConfigStore _config;

    /// <summary>Initializes a new instance of the <see cref="PresetRingProvider"/> class.</summary>
    /// <param name="config">Presets.</param>
    public PresetRingProvider(IConfigStore config) => _config = config;

    /// <inheritdoc />
    public string Id => ProviderId;

    /// <inheritdoc />
    public IReadOnlyList<RingItem> GetItems(ActionContext context, int count) =>
        _config.Presets.Presets
            .Take(Math.Max(0, count))
            .Select(p => new RingItem(
                p.Name,
                PresetIcon,
                "image.convert",
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["preset"] = p.Name },
                Description: $"Convert with the \"{p.Name}\" preset",
                Subtitle: p.Summary))
            .ToList();
}
