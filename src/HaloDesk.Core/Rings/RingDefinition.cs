using System.Text.Json.Serialization;

namespace HaloDesk.Core.Rings;

/// <summary>A named ring of up to eight slices, with the rules that decide when it is shown.</summary>
/// <param name="Name">Ring name. The ring named <see cref="DefaultName"/> is the fallback.</param>
/// <param name="Items">Slices in clockwise order starting at 12 o'clock.</param>
/// <param name="Match">When the ring applies; <see langword="null"/> for the default ring.</param>
/// <param name="Priority">Higher wins when several rings match.</param>
public sealed record RingDefinition(
    string Name,
    IReadOnlyList<RingItem> Items,
    RingMatch? Match = null,
    int Priority = 0)
{
    /// <summary>The maximum number of slices per ring.</summary>
    public const int MaxItems = 8;

    /// <summary>The name of the required fallback ring.</summary>
    public const string DefaultName = "default";

    /// <summary>The name of the ring opened by the clipboard hotkey. It needs no <c>match</c> rule.</summary>
    public const string ClipboardName = "Clipboard";
}

/// <summary>Rules that select a ring from the captured context.</summary>
/// <param name="Processes">Foreground process names (without <c>.exe</c>, case-insensitive), e.g. <c>chrome</c>.</param>
/// <param name="Extensions">File extensions of the Explorer selection, e.g. <c>.png</c> (the dot is optional).</param>
/// <param name="AllowMixedSelection">
/// When <see langword="false"/> (default) every selected file must have one of <paramref name="Extensions"/>.
/// When <see langword="true"/> one matching file is enough.
/// </param>
public sealed record RingMatch(
    IReadOnlyList<string>? Processes = null,
    IReadOnlyList<string>? Extensions = null,
    bool AllowMixedSelection = false)
{
    /// <summary>Gets a value indicating whether the rule has file extensions.</summary>
    [JsonIgnore]
    public bool HasExtensions => Extensions is { Count: > 0 };

    /// <summary>Gets a value indicating whether the rule has process names.</summary>
    [JsonIgnore]
    public bool HasProcesses => Processes is { Count: > 0 };
}

/// <summary>The contents of <c>rings.json</c>.</summary>
/// <param name="Rings">All rings, in file order.</param>
/// <param name="Version">Schema version (currently 1).</param>
public sealed record RingsDocument(IReadOnlyList<RingDefinition> Rings, int Version = 1)
{
    /// <summary>Gets the required fallback ring.</summary>
    [JsonIgnore]
    public RingDefinition Default =>
        Rings.First(r => string.Equals(r.Name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds a ring by name (case-insensitive).</summary>
    /// <param name="name">Ring name.</param>
    /// <returns>The ring, or <see langword="null"/>.</returns>
    public RingDefinition? Find(string name) =>
        Rings.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
}
