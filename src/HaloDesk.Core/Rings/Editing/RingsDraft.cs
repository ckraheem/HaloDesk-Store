using System.Collections.ObjectModel;
using HaloDesk.Core.Config;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>The whole <c>rings.json</c> as the ring editor edits it.</summary>
public sealed class RingsDraft : EditableBase
{
    private RingsDraft(int version, IEnumerable<RingDraft> rings)
    {
        Version = version;
        Rings = Track(rings);
    }

    /// <summary>Gets the schema version, kept as loaded.</summary>
    public int Version { get; }

    /// <summary>Gets the rings in file order (order breaks priority ties).</summary>
    public ObservableCollection<RingDraft> Rings { get; }

    /// <summary>Creates a draft from a document.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The draft.</returns>
    public static RingsDraft From(RingsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new RingsDraft(document.Version, document.Rings.Select(RingDraft.From));
    }

    /// <summary>Converts back to a document.</summary>
    /// <returns>The document.</returns>
    public RingsDocument ToDocument() => new([.. Rings.Select(r => r.ToDefinition())], Version);

    /// <summary>Checks the draft with the same rules as loading <c>rings.json</c>.</summary>
    /// <returns>The problems; empty when it can be saved.</returns>
    public IReadOnlyList<ConfigError> Validate() => ConfigParser.Validate(ToDocument());

    /// <summary>Picks a ring name not used yet: <paramref name="name"/>, then "name 2", "name 3", …</summary>
    /// <param name="name">Wanted name.</param>
    /// <returns>A free name.</returns>
    public string FreeName(string name) => RingImport.FreeName(name, Rings.Select(r => r.Name));
}
