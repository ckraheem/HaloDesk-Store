using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>An action in the editor's palette.</summary>
/// <param name="Id">Action id.</param>
/// <param name="Title">Title.</param>
/// <param name="Icon">Glyph.</param>
/// <param name="UsedIn">Where the selected ring already uses it (e.g. "Top level, Encode"), or <see langword="null"/> when it doesn't.</param>
internal sealed record PaletteEntry(string Id, string Title, string Icon, string? UsedIn = null)
{
    /// <summary>Group header shown above "not yet in the ring" actions.</summary>
    public const string NotInRing = "Not in this ring yet";

    /// <summary>Group header shown above actions the ring already has.</summary>
    public const string InRing = "Already in this ring";

    /// <summary>Gets a value indicating whether the selected ring already uses the action.</summary>
    public bool IsInRing => UsedIn is not null;

    /// <summary>Gets the palette group.</summary>
    public string Group => IsInRing ? InRing : NotInRing;
}

/// <summary>
/// The Rings page: a <see cref="RingsDraft"/> of <c>rings.json</c> that is edited in memory and saved on demand (with a backup
/// of the previous file). Invalid drafts cannot be saved; the problems are listed inline.
/// </summary>
internal sealed partial class RingEditorViewModel : ObservableObject
{
    private readonly IConfigStore _config;
    private readonly IActionRegistry _registry;
    private readonly Stack<(string Title, ObservableCollection<SliceDraft> Slices)> _path = new();
    private string _savedJson = string.Empty;

    [ObservableProperty]
    private RingsDraft _draft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRing), nameof(CanEditMatch), nameof(CanRenameOrDelete))]
    private RingDraft? _selectedRing;

    [ObservableProperty]
    private ObservableCollection<SliceDraft> _level = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSlice))]
    private SliceDraft? _selectedSlice;

    [ObservableProperty]
    private string _breadcrumb = string.Empty;

    [ObservableProperty]
    private string _paletteFilter = string.Empty;

    [ObservableProperty]
    private System.ComponentModel.ICollectionView _paletteEntries = new System.Windows.Data.ListCollectionView(new List<PaletteEntry>());

    [ObservableProperty]
    private bool _hideActionsInRing;

    [ObservableProperty]
    private string _paletteSummary = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<string> _errors = [];

    [ObservableProperty]
    private string? _levelMessage;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private bool _hasExternalChange;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _newProcess = string.Empty;

    [ObservableProperty]
    private string _newExtension = string.Empty;

    public RingEditorViewModel(IConfigStore config, IActionRegistry registry)
    {
        _config = config;
        _registry = registry;
        SliceLabels.Registry = registry;
        AllActions = [.. registry.All.OrderBy(a => a.Id, StringComparer.OrdinalIgnoreCase).Select(a => new PaletteEntry(a.Id, a.Title, a.Icon))];
        _draft = RingsDraft.From(config.Rings);
        Attach(_draft);
        FilterPalette();
        config.RingsChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.BeginInvoke(OnRingsChangedOnDisk);
    }

    /// <summary>Gets every registered action.</summary>
    public IReadOnlyList<PaletteEntry> AllActions { get; }

    public bool HasRing => SelectedRing is not null;

    public bool HasSlice => SelectedSlice is not null;

    /// <summary>Gets a value indicating whether the match rule applies (the default and Clipboard rings need none).</summary>
    public bool CanEditMatch => SelectedRing is { IsBuiltIn: false };

    /// <summary>Gets a value indicating whether the ring may be renamed or deleted (HaloDesk finds default and Clipboard by name).</summary>
    public bool CanRenameOrDelete => SelectedRing is { IsBuiltIn: false };

    /// <summary>Gets a value indicating whether the editor shows a nested ring.</summary>
    public bool IsNested => _path.Count > 0;

    /// <summary>Loads the saved rings again unless there are unsaved edits. Call when the window opens.</summary>
    public void Refresh()
    {
        if (!IsDirty)
        {
            Load(_config.Rings);
        }
    }

    /// <summary>Puts an action on a slice: replaces the action of slice <paramref name="index"/>, or appends a slice when <see langword="null"/>.</summary>
    /// <param name="actionId">Action id.</param>
    /// <param name="index">Slice index in the current level, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if done.</returns>
    public bool DropAction(string actionId, int? index)
    {
        if (SelectedRing is null)
        {
            return false;
        }

        if (index is { } i && i >= 0 && i < Level.Count)
        {
            var target = Level[i];
            if (target.Kind == SliceKind.Provider)
            {
                LevelMessage = "That slot is filled automatically (clipboard history or presets); drop the action on another slice.";
                return false;
            }

            // Turning a submenu into an action drops its children; keep them recoverable with Revert.
            target.Kind = SliceKind.Action;
            target.ActionId = actionId;
            target.Children.Clear();
            target.Args.Clear();
            target.Title = string.Empty;
            target.Icon = string.Empty;
            SelectedSlice = target;
            return true;
        }

        if (!RingDraft.HasRoom(Level))
        {
            LevelMessage = $"A ring holds at most {RingDefinition.MaxItems} slices. Drop the action on a slice to replace it, or nest a submenu.";
            return false;
        }

        var slice = SliceDraft.ForAction(actionId);
        Level.Add(slice);
        SelectedSlice = slice;
        return true;
    }

    /// <summary>Moves a slice to another position in the current level.</summary>
    /// <param name="from">Current index.</param>
    /// <param name="to">New index.</param>
    public void MoveSlice(int from, int to)
    {
        if (from < 0 || from >= Level.Count || to < 0 || to >= Level.Count || from == to)
        {
            return;
        }

        var slice = Level[from];
        Level.Move(from, to);
        SelectedSlice = slice;
    }

    /// <summary>Adds the rings in an exported file; name clashes get "(imported)".</summary>
    /// <param name="path">File.</param>
    /// <returns>A message for the user.</returns>
    public string Import(string path)
    {
        var result = ConfigParser.ParseRingsFragment(File.ReadAllText(path));
        if (!result.IsSuccess)
        {
            return $"Nothing imported: {result.Errors[0]}";
        }

        var (merged, names) = RingImport.Merge(Draft.ToDocument(), result.Value!.Rings);
        var keep = SelectedRing?.Name;
        Load(merged, keepSavedState: true);
        SelectedRing = Draft.Rings.FirstOrDefault(r => r.Name == names[0]) ?? Draft.Rings.FirstOrDefault(r => r.Name == keep);
        return names.Count == 1 ? $"Imported \"{names[0]}\". Save to keep it." : $"Imported {names.Count} rings. Save to keep them.";
    }

    /// <summary>Writes the selected ring, or all rings, to a file in the <c>rings.json</c> format.</summary>
    /// <param name="path">File.</param>
    /// <param name="all">Whether to export every ring.</param>
    public void Export(string path, bool all)
    {
        var document = Draft.ToDocument();
        var rings = all || SelectedRing is null ? document.Rings : [SelectedRing.ToDefinition()];
        File.WriteAllText(path, ConfigParser.SerializeRings(document with { Rings = rings }) + Environment.NewLine);
    }

    partial void OnSelectedRingChanged(RingDraft? value)
    {
        _path.Clear();
        Level = value?.Slices ?? [];
        SelectedSlice = null;
        UpdateLevelInfo();
        FilterPalette();
    }

    partial void OnPaletteFilterChanged(string value) => FilterPalette();

    partial void OnHideActionsInRingChanged(bool value) => FilterPalette();

    private void Load(RingsDocument document, bool keepSavedState = false)
    {
        var selected = SelectedRing?.Name;
        Draft.Changed -= OnDraftChanged;
        Draft = RingsDraft.From(document);
        Attach(Draft);
        if (!keepSavedState)
        {
            _savedJson = ConfigParser.SerializeRings(document);
        }

        SelectedRing = Draft.Rings.FirstOrDefault(r => string.Equals(r.Name, selected, StringComparison.OrdinalIgnoreCase)) ?? Draft.Rings.FirstOrDefault();
        HasExternalChange = false;
        OnDraftChanged(this, EventArgs.Empty);
    }

    private void Attach(RingsDraft draft)
    {
        draft.Changed += OnDraftChanged;
        if (_savedJson.Length == 0)
        {
            _savedJson = ConfigParser.SerializeRings(draft.ToDocument());
        }
    }

    private void OnDraftChanged(object? sender, EventArgs e)
    {
        var document = Draft.ToDocument();
        IsDirty = ConfigParser.SerializeRings(document) != _savedJson;
        Errors = [.. ConfigParser.Validate(document).Select(err => err.Message)];
        Status = IsDirty ? "Unsaved changes" : "All changes saved";
        UpdateLevelInfo();
        FilterPalette();
        SaveCommand.NotifyCanExecuteChanged();
        RevertCommand.NotifyCanExecuteChanged();
    }

    private void OnRingsChangedOnDisk()
    {
        var onDisk = ConfigParser.SerializeRings(_config.Rings);
        if (onDisk == _savedJson)
        {
            return; // Our own save.
        }

        if (IsDirty)
        {
            HasExternalChange = true; // Ask before throwing away the user's edits.
        }
        else
        {
            Load(_config.Rings);
        }
    }

    private void UpdateLevelInfo()
    {
        // The stack holds each opened submenu's title; oldest first reads ring › submenu › nested submenu.
        Breadcrumb = SelectedRing is null
            ? string.Empty
            : string.Join("  ›  ", _path.Reverse().Select(p => p.Title).Prepend(SelectedRing.Name));
        LevelMessage = SelectedRing is null ? null : RingDraft.SlicesError(Level);
        OnPropertyChanged(nameof(IsNested));
        AddSubmenuCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Rebuilds the palette: actions the selected ring doesn't have yet first, then the ones it already has with where they
    /// are, so it is clear what adding one would change.
    /// </summary>
    private void FilterPalette()
    {
        var filter = PaletteFilter.Trim();
        var usage = SelectedRing is null ? null : ActionUsage.Find(SelectedRing.Slices);
        var entries = new List<PaletteEntry>();
        var inRing = 0;
        foreach (var action in AllActions)
        {
            var entry = usage is not null && usage.TryGetValue(action.Id, out var places) ? action with { UsedIn = Describe(places) } : action;
            inRing += entry.IsInRing ? 1 : 0;
            if ((filter.Length == 0 || action.Id.Contains(filter, StringComparison.OrdinalIgnoreCase) || action.Title.Contains(filter, StringComparison.OrdinalIgnoreCase))
                && !(HideActionsInRing && entry.IsInRing))
            {
                entries.Add(entry);
            }
        }

        // Keep the list (and its scroll position) when nothing changed, e.g. while typing a slice's title.
        if (PaletteEntries.SourceCollection is List<PaletteEntry> current && current.SequenceEqual(entries))
        {
            return;
        }

        var view = new System.Windows.Data.ListCollectionView(entries);
        view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(PaletteEntry.Group)));
        view.SortDescriptions.Add(new System.ComponentModel.SortDescription(nameof(PaletteEntry.IsInRing), System.ComponentModel.ListSortDirection.Ascending));
        view.SortDescriptions.Add(new System.ComponentModel.SortDescription(nameof(PaletteEntry.Id), System.ComponentModel.ListSortDirection.Ascending));
        PaletteEntries = view;
        PaletteSummary = SelectedRing is null ? string.Empty : $"{SelectedRing.Name} uses {inRing} of {AllActions.Count} actions.";
    }

    private static string Describe(IReadOnlyList<string> places)
    {
        var names = places.Select(p => p.Length == 0 ? "top level" : p + " ›").Distinct(StringComparer.Ordinal).ToList();
        var where = string.Join(", ", names);
        return places.Count > 1 ? $"In this ring {places.Count}×: {where}" : $"In this ring: {where}";
    }

    private bool CanSave() => IsDirty && Errors.Count == 0;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var result = _config.SaveRings(Draft.ToDocument());
        if (!result.IsSuccess)
        {
            Errors = [.. result.Errors.Select(e => e.Message)];
            Status = "Not saved";
            return;
        }

        _savedJson = ConfigParser.SerializeRings(result.Value!);
        OnDraftChanged(this, EventArgs.Empty);
        Status = "Saved. The previous rings.json is in the backups folder.";
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Revert() => Load(_config.Rings);

    [RelayCommand]
    private void ReloadFromDisk() => Load(_config.Rings);

    [RelayCommand]
    private void NewRing()
    {
        var ring = new RingDraft(Draft.FreeName("New ring"));
        ring.Slices.Add(SliceDraft.ForAction("launch.app"));
        ring.Slices[0].Args.Add(new ArgDraft("path", "notepad"));
        Draft.Rings.Add(ring);
        SelectedRing = ring;
    }

    [RelayCommand]
    private void DuplicateRing()
    {
        if (SelectedRing is null)
        {
            return;
        }

        var copy = SelectedRing.Clone(Draft.FreeName(SelectedRing.Name + " copy"));
        if (SelectedRing.IsBuiltIn && !copy.Processes.Any() && !copy.Extensions.Any())
        {
            copy.Processes.Add("notepad"); // A copy of default needs a match rule of its own; give it an example to edit.
        }

        Draft.Rings.Insert(Draft.Rings.IndexOf(SelectedRing) + 1, copy);
        SelectedRing = copy;
    }

    [RelayCommand]
    private void DeleteRing()
    {
        if (SelectedRing is not { IsBuiltIn: false } ring)
        {
            return;
        }

        var index = Draft.Rings.IndexOf(ring);
        Draft.Rings.Remove(ring);
        SelectedRing = Draft.Rings.ElementAtOrDefault(Math.Min(index, Draft.Rings.Count - 1));
    }

    private bool CanAddSubmenu() => SelectedRing is not null && RingDraft.HasRoom(Level) && _path.Count < 2;

    [RelayCommand(CanExecute = nameof(CanAddSubmenu))]
    private void AddSubmenu()
    {
        var submenu = new SliceDraft(SliceKind.Submenu) { Title = "More" };
        Level.Add(submenu);
        SelectedSlice = submenu;
    }

    [RelayCommand]
    private void AddPaletteAction(PaletteEntry? entry)
    {
        if (entry is not null)
        {
            DropAction(entry.Id, null);
        }
    }

    [RelayCommand]
    private void RemoveSlice()
    {
        if (SelectedSlice is null)
        {
            return;
        }

        var index = Level.IndexOf(SelectedSlice);
        Level.Remove(SelectedSlice);
        SelectedSlice = Level.ElementAtOrDefault(Math.Min(index, Level.Count - 1));
    }

    [RelayCommand]
    private void MoveSliceUp()
    {
        if (SelectedSlice is not null)
        {
            var index = Level.IndexOf(SelectedSlice);
            MoveSlice(index, index - 1);
        }
    }

    [RelayCommand]
    private void MoveSliceDown()
    {
        if (SelectedSlice is not null)
        {
            var index = Level.IndexOf(SelectedSlice);
            MoveSlice(index, index + 1);
        }
    }

    [RelayCommand]
    private void OpenSubmenu()
    {
        if (SelectedSlice is not { Kind: SliceKind.Submenu } submenu)
        {
            return;
        }

        _path.Push((SliceLabels.Title(submenu.Title, null, SliceKind.Submenu, null), Level));
        Level = submenu.Children;
        SelectedSlice = null;
        UpdateLevelInfo();
    }

    [RelayCommand]
    private void GoUp()
    {
        if (_path.TryPop(out var parent))
        {
            var child = Level;
            Level = parent.Slices;
            SelectedSlice = Level.FirstOrDefault(s => ReferenceEquals(s.Children, child));
            UpdateLevelInfo();
        }
    }

    [RelayCommand]
    private void AddArg() => SelectedSlice?.Args.Add(new ArgDraft());

    [RelayCommand]
    private void RemoveArg(ArgDraft? arg)
    {
        if (arg is not null)
        {
            SelectedSlice?.Args.Remove(arg);
        }
    }

    [RelayCommand]
    private void AddProcess()
    {
        var name = Path.GetFileNameWithoutExtension(NewProcess.Trim());
        if (SelectedRing is not null && name.Length > 0 && !SelectedRing.Processes.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            SelectedRing.Processes.Add(name);
        }

        NewProcess = string.Empty;
    }

    [RelayCommand]
    private void RemoveProcess(string? name)
    {
        if (name is not null)
        {
            SelectedRing?.Processes.Remove(name);
        }
    }

    [RelayCommand]
    private void AddExtension()
    {
        var text = NewExtension.Trim();
        var extension = text.Length == 0 ? text : (text[0] == '.' ? text : "." + text).ToLowerInvariant();
        if (SelectedRing is not null && extension.Length > 1 && !SelectedRing.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            SelectedRing.Extensions.Add(extension);
        }

        NewExtension = string.Empty;
    }

    [RelayCommand]
    private void RemoveExtension(string? extension)
    {
        if (extension is not null)
        {
            SelectedRing?.Extensions.Remove(extension);
        }
    }
}
