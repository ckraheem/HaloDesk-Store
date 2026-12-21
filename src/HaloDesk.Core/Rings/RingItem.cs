using System.Text.Json.Serialization;

namespace HaloDesk.Core.Rings;

/// <summary>One slice of a ring: an action with arguments, a nested ring, or a provider that fills slices at open time.</summary>
/// <param name="Title">Display title; falls back to the action's title when <see langword="null"/>.</param>
/// <param name="Icon">Segoe Fluent Icons glyph; falls back to the action's icon when <see langword="null"/>.</param>
/// <param name="ActionId">Action to run. <see langword="null"/> for a nested ring or a provider.</param>
/// <param name="Args">Arguments passed to the action, or to the provider (for example <c>count</c>).</param>
/// <param name="Items">Child slices for a nested ring; at most <see cref="RingDefinition.MaxItems"/>.</param>
/// <param name="Provider">
/// Id of an <see cref="IRingItemProvider"/> that replaces this entry with generated slices when the ring opens,
/// for example <c>clipboard.history</c>.
/// </param>
/// <param name="Description">Optional tooltip text.</param>
/// <param name="Subtitle">Optional second line under the title, for example <c>70%</c> or <c>720p</c>.</param>
public sealed record RingItem(
    string? Title,
    string? Icon,
    string? ActionId,
    IReadOnlyDictionary<string, string>? Args = null,
    IReadOnlyList<RingItem>? Items = null,
    string? Provider = null,
    string? Description = null,
    string? Subtitle = null)
{
    /// <summary>Gets a value indicating whether this slice opens a nested ring.</summary>
    [JsonIgnore]
    public bool IsSubmenu => Items is { Count: > 0 };

    /// <summary>Gets a value indicating whether this entry is filled by a provider.</summary>
    [JsonIgnore]
    public bool IsProvider => !string.IsNullOrWhiteSpace(Provider);
}
