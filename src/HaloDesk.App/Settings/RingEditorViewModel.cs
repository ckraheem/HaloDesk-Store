using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>An action in the editor's list.</summary>
/// <param name="Id">Action id.</param>
/// <param name="Title">Title.</param>
/// <param name="Icon">Glyph.</param>
/// <param name="Group">Heading it is listed under.</param>
/// <param name="Description">What it does, in one sentence.</param>
/// <param name="UsedIn">Where the selected ring already uses it (e.g. "Top level, Encode"), or <see langword="null"/> when it doesn't.</param>
internal sealed record PaletteEntry(string Id, string Title, string Icon, string Group, string Description, string? UsedIn = null)
{
    /// <summary>Gets a value indicating whether the selected ring already uses the action.</summary>
    public bool IsInRing => UsedIn is not null;

    /// <inheritdoc />
    public override string ToString() => Title; // screen readers read list rows this way
}

/// <summary>One numbered step of a guide.</summary>
/// <param name="Number">Number.</param>
/// <param name="Text">What to do.</param>
internal sealed record GuideStep(int Number, string Text);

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
    [NotifyPropertyChangedFor(nameof(HasRing), nameof(CanEditMatch), nameof(CanRenameOrDelete), nameof(BuiltInNote), nameof(NextStep))]
    private RingDraft? _selectedRing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NextStep))]
    private ObservableCollection<SliceDraft> _level = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSlice), nameof(NextStep))]
    private SliceDraft? _selectedSlice;

    [ObservableProperty]
    private IReadOnlyList<FieldDraft> _fields = [];

    [ObservableProperty]
    private string _sliceDescription = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExample), nameof(GuideSteps))]
    private ActionGuide _guide = ActionGuide.None;

    [ObservableProperty]
    private string _fieldsNote = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<string> _unfinished = [];

    [ObservableProperty]
    private bool _isMatchOpen;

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
    private IReadOnlyList<ArgDraft> _otherArgs = [];

    [ObservableProperty]
    private IReadOnlyList<FieldChoice> _ringApps = [];

    [ObservableProperty]
    private IReadOnlyList<RingPriority> _priorities = RingWords.Priorities(0);

    private IReadOnlyList<Platform.Windows.Shell.InstalledApp> _apps = [];
    private Task? _loadingApps;

    public RingEditorViewModel(IConfigStore config, IActionRegistry registry)
    {
        _config = config;
        _registry = registry;
        SliceLabels.Registry = registry;
        // An entry of the clipboard history is only ever put into a ring by the history itself.
        var groups = ActionCatalog.Groups.ToList();
        AllActions = [.. registry.All.Where(a => a.Id != "clipboard.pasteHistory")
            .Select(a => (Action: a, Info: ActionCatalog.Find(a.Id)))
            .OrderBy(x => groups.IndexOf(x.Info.Group)).ThenBy(x => x.Info.Name ?? x.Action.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new PaletteEntry(x.Action.Id, x.Info.Name ?? x.Action.Title, x.Action.Icon, x.Info.Group, x.Info.Description))];
        _draft = RingsDraft.From(config.Rings);
        Attach(_draft);
        FilterPalette();
        config.RingsChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.BeginInvoke(OnRingsChangedOnDisk);
    }

    /// <summary>Gets every registered action.</summary>
    public IReadOnlyList<PaletteEntry> AllActions { get; }

    public bool HasRing => SelectedRing is not null;

    public bool HasSlice => SelectedSlice is not null;

    public bool HasExample => Guide.Before.Length + Guide.After.Length > 0;

    /// <summary>Gets the guide's steps with their numbers.</summary>
    public IReadOnlyList<GuideStep> GuideSteps => [.. Guide.Steps.Select((text, i) => new GuideStep(i + 1, text))];

    /// <summary>Gets what to do next while no slice is chosen.</summary>
    public string NextStep => SelectedRing is null || SelectedSlice is not null ? string.Empty
        : Level.Count == 0 ? "This ring is empty. Press + next to something on the right to add it."
        : "Click a slice to change what it does.";

    /// <summary>Gets a value indicating whether the match rule applies (the default and Clipboard rings need none).</summary>
    public bool CanEditMatch => SelectedRing is { IsBuiltIn: false };

    /// <summary>Gets a value indicating whether the ring may be renamed or deleted (HaloDesk finds default and Clipboard by name).</summary>
    public bool CanRenameOrDelete => SelectedRing is { IsBuiltIn: false };

    /// <summary>Gets when a built-in ring opens; its name and rule cannot be changed.</summary>
    public string? BuiltInNote => SelectedRing is not { IsBuiltIn: true } ring ? null
        : string.Equals(ring.Name, RingDefinition.DefaultName, StringComparison.OrdinalIgnoreCase)
            ? "This ring opens when no other ring fits the app you are in or the files you selected."
            : "This ring opens with the clipboard hotkey (see General).";

    /// <summary>Gets a value indicating whether the editor shows a nested ring.</summary>
    public bool IsNested => _path.Count > 0;

    /// <summary>Loads the saved rings again unless there are unsaved edits. Call when the window opens.</summary>
    public void Refresh()
    {
        _loadingApps ??= LoadAppsAsync();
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
            target.UseAction(actionId);
            SelectedSlice = target;
            UpdateFields();
            return true;
        }

        if (!RingDraft.HasRoom(Level))
        {
            LevelMessage = $"A ring holds at most {RingDefinition.MaxItems} slices. Drop the action on a slice to replace it, or nest a submenu.";
            return false;
        }

        var slice = SliceDraft.ForAction(actionId);
        Level.Add(slice);
        IsMatchOpen = false; // make room for the new slice's settings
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
        Priorities = RingWords.Priorities(value?.Priority ?? 0);
        IsMatchOpen = value is { IsBuiltIn: false, Processes.Count: 0, Extensions.Count: 0 };
        UpdateLevelInfo();
        FilterPalette();
    }

    partial void OnSelectedSliceChanged(SliceDraft? value) => UpdateFields();

    /// <summary>Lists the settings of the selected slice's action.</summary>
    private void UpdateFields()
    {
        if (SelectedSlice is not { } slice)
        {
            Fields = [];
            SliceDescription = string.Empty;
            FieldsNote = string.Empty;
            Guide = ActionGuide.None;
            OtherArgs = [];
            return;
        }

        var info = ActionCatalog.Find(slice.ActionId);
        SliceDescription = slice.Kind switch
        {
            SliceKind.Submenu => "Opens a smaller ring with more slices.",
            SliceKind.Provider => slice.Provider == "image.presets" ? "Shows your picture presets when the ring opens." : "Shows what you copied last when the ring opens.",
            _ => info.Description,
        };
        var fields = slice.Kind switch
        {
            SliceKind.Submenu => [],
            SliceKind.Provider => ActionCatalog.ProviderFields,
            _ => info.Fields,
        };
        Fields = [.. fields.Select(f => new FieldDraft(slice, f, MoreChoices(f.ChoiceSource)))];
        FieldsNote = fields.Count == 0 ? string.Empty
            : fields.Any(f => f.Missing is not null) ? "Settings" : "Settings (fine as they are)";
        OtherArgs = slice.OtherArgs();
        UpdateGuide();
    }

    /// <summary>Explains the chosen slice with the user's own hotkey and names.</summary>
    private void UpdateGuide()
    {
        if (SelectedSlice is not { } slice || SelectedRing is not { } ring)
        {
            return;
        }

        var clipboard = string.Equals(ring.Name, RingDefinition.ClipboardName, StringComparison.OrdinalIgnoreCase);
        var hotkey = clipboard ? _config.Settings.ClipboardHotkey : _config.Settings.Hotkey;
        var open = (hotkey.Length > 0 ? $"Press {hotkey}" : "Open the ring")
            + string.Concat(_path.Reverse().Select(p => $", point at \"{p.Title}\""));
        var name = SliceLabels.Title(slice.Title, slice.ActionId, slice.Kind, slice.Provider);
        Guide = slice.Kind switch
        {
            SliceKind.Submenu => new ActionGuide("One ring has room for eight slices. A submenu holds eight more.", [$"{open}, then point at \"{name}\" until the smaller ring opens.", "Click a slice in it. The middle of the ring goes back."]),
            SliceKind.Provider when slice.Provider == "image.presets" => new ActionGuide("You prepare pictures the same way again and again.", ["Select pictures in File Explorer.", $"{open}, then click a preset. You make presets on the Presets page."]),
            SliceKind.Provider => new ActionGuide("You copied something else in between and need the earlier text again.", ["Click where you want the text.", $"{open}, then click one of the texts you copied before.", "It is typed there."]),
            _ => ActionGuide.For(slice.ActionId, slice.ArgMap(), $"{open}, then click \"{name}\"."),
        };
    }

    /// <summary>Lists the saved queries; the two samples are written on first use, so they count too.</summary>
    private static IEnumerable<string> Queries()
    {
        var folder = Hosting.AppPaths.QueriesDirectory;
        var files = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.sql").Select(f => Path.GetFileName(f)!) : [];
        return files.Concat(["customer.sql", "customers.sql"]).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
    }

    private async Task LoadAppsAsync()
    {
        _apps = await Platform.Windows.Shell.InstalledApps.ListAsync();
        ListRingApps();
        UpdateFields(); // a program may be on screen already, still without its list
    }

    /// <summary>Gets the kinds of files a ring can open for, in the order of <see cref="RingWords.FileChoices"/>.</summary>
    public IReadOnlyList<FieldChoice> FileChoices { get; } = [.. RingWords.FileChoices.Select(k => new FieldChoice(k.Label, k.Label))];

    /// <summary>Lists the apps a ring can open for: the ones open now first, then every installed one.</summary>
    public void ListRingApps()
    {
        var open = OpenApp.List();
        RingApps = [.. open.Select(a => new FieldChoice(a.Process, a.Name + " (open now)")),
            .. _apps.Where(a => a.Process is not null && !open.Any(o => string.Equals(o.Process, a.Process, StringComparison.OrdinalIgnoreCase)))
                .DistinctBy(a => a.Process, StringComparer.OrdinalIgnoreCase).Select(a => new FieldChoice(a.Process!, a.Name))];
    }

    private IEnumerable<FieldChoice> MoreChoices(string? source) => source switch
    {
        "presets" => _config.Presets?.Presets.Select(p => new FieldChoice(p.Name, p.Name)) ?? [],
        "apps" => _apps.Select(a => new FieldChoice(a.Path, a.Name)),
        "queries" => Queries().Select(f => new FieldChoice(f, f)),
        "languages" => Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages.Select(l => new FieldChoice(l.LanguageTag, l.DisplayName)),
        _ => [],
    };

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
        // The file's own checks have the last word; their technical wording shows only if the plain check misses something.
        var blocking = ConfigParser.Validate(document);
        var plain = RingWords.Problems(Draft);
        Errors = blocking.Count == 0 ? [] : plain.Count > 0 ? plain : [.. blocking.Select(err => err.Message)];
        var unfinished = RingWords.Unfinished(Draft);
        Unfinished = unfinished.Count <= 2 ? unfinished : [unfinished[0], $"{unfinished.Count - 1} more slices, marked with a yellow sign"];
        foreach (var field in Fields)
        {
            field.Refresh();
        }

        UpdateGuide();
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
            : string.Join("  ›  ", _path.Reverse().Select(p => p.Title).Prepend(RingWords.Ring(SelectedRing.Name)));
        LevelMessage = SelectedRing is null || Level.Count == 0 ? null : RingDraft.SlicesError(Level); // empty: NextStep says it
        OnPropertyChanged(nameof(IsNested));
        OnPropertyChanged(nameof(NextStep));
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
            if ((filter.Length == 0 || action.Id.Contains(filter, StringComparison.OrdinalIgnoreCase) || action.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || action.Description.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || action.Group.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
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
        PaletteEntries = view;
        PaletteSummary = SelectedRing is null ? string.Empty : $"{RingWords.Ring(SelectedRing.Name)} uses {inRing} of {AllActions.Count}.";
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

        var copy = SelectedRing.Clone(Draft.FreeName(RingWords.Ring(SelectedRing.Name) + " copy"));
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
    private void RemoveArg(ArgDraft? arg)
    {
        if (arg is not null && SelectedSlice is { } slice)
        {
            slice.Args.Remove(arg);
            OtherArgs = slice.OtherArgs();
        }
    }

    /// <summary>Lets the ring open for an app.</summary>
    /// <param name="process">Process name.</param>
    public void AddProcess(string process)
    {
        if (SelectedRing is { } ring && !ring.Processes.Contains(process, StringComparer.OrdinalIgnoreCase))
        {
            ring.Processes.Add(process);
        }
    }

    [RelayCommand]
    private void RemoveProcess(string? name)
    {
        if (name is not null)
        {
            SelectedRing?.Processes.Remove(name);
        }
    }

    /// <summary>Lets the ring open for files, such as all picture types.</summary>
    /// <param name="extensions">Their extensions.</param>
    public void AddExtensions(IEnumerable<string> extensions)
    {
        foreach (var extension in extensions)
        {
            if (SelectedRing is { } ring && !ring.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                ring.Extensions.Add(extension);
            }
        }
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
