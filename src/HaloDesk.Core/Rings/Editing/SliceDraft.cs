using System.Collections.ObjectModel;
using HaloDesk.Core.Config;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>What a slice does.</summary>
public enum SliceKind
{
    /// <summary>Runs an action.</summary>
    Action,

    /// <summary>Opens a nested ring.</summary>
    Submenu,

    /// <summary>Filled by a provider when the ring opens (e.g. clipboard history).</summary>
    Provider,
}

/// <summary>One action argument in the editor.</summary>
public sealed class ArgDraft : EditableBase
{
    private string _key;
    private string _value;

    /// <summary>Initializes a new instance of the <see cref="ArgDraft"/> class.</summary>
    /// <param name="key">Name.</param>
    /// <param name="value">Value.</param>
    public ArgDraft(string key = "", string value = "")
    {
        _key = key;
        _value = value;
    }

    /// <summary>Gets or sets the argument name.</summary>
    public string Key { get => _key; set => Set(ref _key, value ?? string.Empty); }

    /// <summary>Gets or sets the value.</summary>
    public string Value { get => _value; set => Set(ref _value, value ?? string.Empty); }
}

/// <summary>An editable <see cref="RingItem"/>. Converting back with <see cref="ToItem"/> loses nothing.</summary>
public sealed class SliceDraft : EditableBase
{
    private SliceKind _kind;
    private string _title;
    private string _icon;
    private string _description;
    private string _subtitle;
    private string _actionId;
    private string _provider;

    /// <summary>Initializes a new instance of the <see cref="SliceDraft"/> class.</summary>
    /// <param name="kind">What the slice does.</param>
    public SliceDraft(SliceKind kind = SliceKind.Action)
    {
        _kind = kind;
        _title = _icon = _description = _subtitle = _actionId = _provider = string.Empty;
        Args = Track<ArgDraft>([]);
        Children = Track<SliceDraft>([]);
    }

    /// <summary>Gets or sets what the slice does.</summary>
    public SliceKind Kind { get => _kind; set => Set(ref _kind, value); }

    /// <summary>Gets or sets the title (empty: the action's own title).</summary>
    public string Title { get => _title; set => Set(ref _title, value ?? string.Empty); }

    /// <summary>Gets or sets the icon glyph (empty: the action's own icon).</summary>
    public string Icon { get => _icon; set => Set(ref _icon, value ?? string.Empty); }

    /// <summary>Gets or sets the tooltip text.</summary>
    public string Description { get => _description; set => Set(ref _description, value ?? string.Empty); }

    /// <summary>Gets or sets the optional second line under the title (e.g. "70%").</summary>
    public string Subtitle { get => _subtitle; set => Set(ref _subtitle, value ?? string.Empty); }

    /// <summary>Gets or sets the action id (for <see cref="SliceKind.Action"/>).</summary>
    public string ActionId { get => _actionId; set => Set(ref _actionId, value ?? string.Empty); }

    /// <summary>Gets or sets the provider id (for <see cref="SliceKind.Provider"/>).</summary>
    public string Provider { get => _provider; set => Set(ref _provider, value ?? string.Empty); }

    /// <summary>Gets the arguments, in file order.</summary>
    public ObservableCollection<ArgDraft> Args { get; }

    /// <summary>Gets the nested slices (for <see cref="SliceKind.Submenu"/>).</summary>
    public ObservableCollection<SliceDraft> Children { get; }

    /// <summary>Gets how many ring slots this entry fills (a provider fills its <c>count</c>).</summary>
    public int Slots => Kind == SliceKind.Provider ? ConfigParser.ProviderSlots(ToItem()) : 1;

    /// <summary>Creates a draft from a ring item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The draft.</returns>
    public static SliceDraft From(RingItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var kind = item.IsProvider ? SliceKind.Provider : item.Items is not null ? SliceKind.Submenu : SliceKind.Action;
        var draft = new SliceDraft(kind)
        {
            Title = item.Title ?? string.Empty,
            Icon = item.Icon ?? string.Empty,
            Description = item.Description ?? string.Empty,
            Subtitle = item.Subtitle ?? string.Empty,
            ActionId = item.ActionId ?? string.Empty,
            Provider = item.Provider ?? string.Empty,
        };

        foreach (var (key, value) in item.Args ?? new Dictionary<string, string>())
        {
            draft.Args.Add(new ArgDraft(key, value));
        }

        foreach (var child in item.Items ?? [])
        {
            draft.Children.Add(From(child));
        }

        return draft;
    }

    /// <summary>Creates an action slice.</summary>
    /// <param name="actionId">Action id.</param>
    /// <returns>The draft.</returns>
    public static SliceDraft ForAction(string actionId) => new(SliceKind.Action) { ActionId = actionId };

    /// <summary>Converts back to a ring item. Empty texts become "not set"; only the fields of the slice's kind are kept.</summary>
    /// <returns>The item.</returns>
    public RingItem ToItem()
    {
        var args = Args.Count == 0
            ? null
            : Args.Where(a => a.Key.Length > 0).GroupBy(a => a.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last().Value, StringComparer.Ordinal);
        return new RingItem(
            NullIfEmpty(Title),
            NullIfEmpty(Icon),
            Kind == SliceKind.Action ? ActionId : null,
            args is { Count: > 0 } ? args : null,
            Kind == SliceKind.Submenu ? [.. Children.Select(c => c.ToItem())] : null,
            Kind == SliceKind.Provider ? Provider : null,
            NullIfEmpty(Description),
            NullIfEmpty(Subtitle));
    }

    /// <summary>Makes a deep copy.</summary>
    /// <returns>The copy.</returns>
    public SliceDraft Clone() => From(ToItem());

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
