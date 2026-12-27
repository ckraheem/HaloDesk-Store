using System.Collections.ObjectModel;
using System.Globalization;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>An editable <see cref="RingDefinition"/>, with the inline checks the ring editor shows.</summary>
public sealed class RingDraft : EditableBase
{
    private string _name;
    private int _priority;
    private bool _allowMixedSelection;

    /// <summary>Initializes a new instance of the <see cref="RingDraft"/> class.</summary>
    /// <param name="name">Ring name.</param>
    public RingDraft(string name = "")
    {
        _name = name;
        Processes = Track<string>([]);
        Extensions = Track<string>([]);
        Slices = Track<SliceDraft>([]);
        Changed += (_, _) => OnPropertyChanged(nameof(Opens));
    }

    /// <summary>Gets or sets the name.</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(IsBuiltIn));
                OnPropertyChanged(nameof(NameError));
            }
        }
    }

    /// <summary>Gets or sets the priority (higher wins).</summary>
    public int Priority { get => _priority; set => Set(ref _priority, value); }

    /// <summary>Gets or sets a value indicating whether one matching file in a mixed selection is enough.</summary>
    public bool AllowMixedSelection { get => _allowMixedSelection; set => Set(ref _allowMixedSelection, value); }

    /// <summary>Gets the foreground process names that select this ring.</summary>
    public ObservableCollection<string> Processes { get; }

    /// <summary>Gets the file extensions that select this ring.</summary>
    public ObservableCollection<string> Extensions { get; }

    /// <summary>Gets the top-level slices.</summary>
    public ObservableCollection<SliceDraft> Slices { get; }

    /// <summary>
    /// Gets a value indicating whether this is the <c>default</c> or <c>Clipboard</c> ring: HaloDesk finds these by name, so they
    /// cannot be renamed or deleted and need no match rule.
    /// </summary>
    public bool IsBuiltIn => IsBuiltInName(Name);

    /// <summary>Gets when the ring opens, in a few words.</summary>
    public string Opens => RingWords.Opens(this);

    /// <summary>Gets the problem with the name, or <see langword="null"/>.</summary>
    public string? NameError => string.IsNullOrWhiteSpace(Name) ? "The ring needs a name." : null;

    /// <summary>Creates a draft from a ring.</summary>
    /// <param name="ring">The ring.</param>
    /// <returns>The draft.</returns>
    public static RingDraft From(RingDefinition ring)
    {
        ArgumentNullException.ThrowIfNull(ring);
        var draft = new RingDraft(ring.Name) { Priority = ring.Priority, AllowMixedSelection = ring.Match?.AllowMixedSelection ?? false };
        foreach (var process in ring.Match?.Processes ?? [])
        {
            draft.Processes.Add(process);
        }

        foreach (var extension in ring.Match?.Extensions ?? [])
        {
            draft.Extensions.Add(extension);
        }

        foreach (var item in ring.Items)
        {
            draft.Slices.Add(SliceDraft.From(item));
        }

        return draft;
    }

    /// <summary>Gets a value indicating whether <paramref name="name"/> is one of the rings HaloDesk looks up by name.</summary>
    /// <param name="name">Ring name.</param>
    /// <returns><see langword="true"/> for <c>default</c> and <c>Clipboard</c>.</returns>
    public static bool IsBuiltInName(string name) =>
        string.Equals(name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, RingDefinition.ClipboardName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Counts the ring slots a list of slices fills.</summary>
    /// <param name="slices">Slices.</param>
    /// <returns>The slot count.</returns>
    public static int SlotCount(IEnumerable<SliceDraft> slices) => slices.Sum(s => s.Slots);

    /// <summary>Gets the problem with a list of slices (too many, or none), or <see langword="null"/>.</summary>
    /// <param name="slices">Slices.</param>
    /// <returns>A message for the editor.</returns>
    public static string? SlicesError(IEnumerable<SliceDraft> slices)
    {
        var slots = SlotCount(slices);
        return slots switch
        {
            0 => "Add at least one slice.",
            > RingDefinition.MaxItems => string.Create(CultureInfo.InvariantCulture, $"A ring holds at most {RingDefinition.MaxItems} slices; this one has {slots}."),
            _ => null,
        };
    }

    /// <summary>Gets a value indicating whether another slice fits into <paramref name="slices"/>.</summary>
    /// <param name="slices">Slices.</param>
    /// <returns><see langword="true"/> if there is room.</returns>
    public static bool HasRoom(IEnumerable<SliceDraft> slices) => SlotCount(slices) < RingDefinition.MaxItems;

    /// <summary>Converts back to a ring. An empty match rule becomes no rule.</summary>
    /// <returns>The ring.</returns>
    public RingDefinition ToDefinition()
    {
        var match = Processes.Count == 0 && Extensions.Count == 0 && !AllowMixedSelection
            ? null
            : new RingMatch(
                Processes.Count == 0 ? null : [.. Processes],
                Extensions.Count == 0 ? null : [.. Extensions],
                AllowMixedSelection);
        return new RingDefinition(Name, [.. Slices.Select(s => s.ToItem())], match, Priority);
    }

    /// <inheritdoc />
    public override string ToString() => $"{RingWords.Ring(Name)}, {Opens}"; // screen readers read list rows this way

    /// <summary>Makes a deep copy with another name.</summary>
    /// <param name="name">The copy's name.</param>
    /// <returns>The copy.</returns>
    public RingDraft Clone(string name)
    {
        var copy = From(ToDefinition());
        copy.Name = name;
        return copy;
    }
}
