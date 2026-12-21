using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.Core.Config;
using HaloDesk.Core.Presets;

namespace HaloDesk.App.Settings;

/// <summary>
/// The Presets page: edits the conversion presets and watch folders of <c>presets.json</c>. Changes save half a second after
/// the last edit, like the General page; a problem is shown inline and nothing is written until it is fixed.
/// </summary>
internal sealed partial class PresetsViewModel : ObservableObject
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(600);

    private readonly IConfigStore _config;
    private readonly DispatcherTimer _saveTimer;
    private string? _lastSaved;
    private bool _loading;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand), nameof(DuplicateCommand), nameof(MoveUpCommand), nameof(MoveDownCommand))]
    private PresetRow? _selected;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _saveStatus = string.Empty;

    public PresetsViewModel(IConfigStore config)
    {
        _config = config;
        _saveTimer = new DispatcherTimer { Interval = SaveDelay };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Save();
        };
        Presets.CollectionChanged += (_, _) => Changed();
        WatchFolders.CollectionChanged += (_, _) => Changed();
    }

    /// <summary>Gets the presets, in file order (also the order of the Presets slice).</summary>
    public ObservableCollection<PresetRow> Presets { get; } = [];

    /// <summary>Gets the watch folders.</summary>
    public ObservableCollection<WatchFolderRow> WatchFolders { get; } = [];

    /// <summary>Gets the formats offered.</summary>
    public IReadOnlyList<string> Formats { get; } = PresetFormats.All;

    /// <summary>Reloads from <c>presets.json</c>. Call when the window opens.</summary>
    public void Refresh() => Load(_config.Presets);

    /// <summary>Called when <c>presets.json</c> was reloaded; our own saves are recognized and leave the page alone.</summary>
    public void OnExternalChanged()
    {
        if (!_saveTimer.IsEnabled && PresetsParser.Serialize(_config.Presets) != _lastSaved)
        {
            Load(_config.Presets);
        }
    }

    /// <summary>Called by rows when any field changes.</summary>
    public void Changed()
    {
        if (_loading)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
        SaveStatus = "Saving…";
    }

    [RelayCommand]
    private void Add()
    {
        var row = new PresetRow(this) { Name = UniqueName("New preset"), Format = "jpg", Quality = "85" };
        Presets.Add(row);
        Selected = row;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate()
    {
        var row = PresetRow.From(this, Selected!.ToPreset(out _) with { Name = UniqueName(Selected.Name + " copy") });
        Presets.Insert(Presets.IndexOf(Selected) + 1, row);
        Selected = row;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Remove()
    {
        var index = Presets.IndexOf(Selected!);
        Presets.RemoveAt(index);
        Selected = Presets.Count == 0 ? null : Presets[Math.Min(index, Presets.Count - 1)];
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveUp() => Move(-1);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveDown() => Move(1);

    [RelayCommand]
    private void AddWatchFolder() =>
        WatchFolders.Add(new WatchFolderRow(this) { Preset = Presets.FirstOrDefault()?.Name ?? string.Empty, MoveOriginalsTo = "originals" });

    [RelayCommand]
    private void RemoveWatchFolder(WatchFolderRow? row)
    {
        if (row is not null)
        {
            WatchFolders.Remove(row);
        }
    }

    private bool HasSelection() => Selected is not null;

    private void Move(int delta)
    {
        var from = Presets.IndexOf(Selected!);
        var to = from + delta;
        if (to >= 0 && to < Presets.Count)
        {
            var row = Selected;
            Presets.Move(from, to);
            Selected = row;
        }
    }

    private string UniqueName(string wanted)
    {
        var name = wanted.Length > PresetsParser.MaxNameLength ? wanted[..PresetsParser.MaxNameLength] : wanted;
        for (var n = 2; Presets.Any(p => string.Equals(p.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)); n++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{wanted} {n}");
        }

        return name;
    }

    private void Load(PresetsDocument document)
    {
        _loading = true;
        try
        {
            var selectedName = Selected?.Name;
            Presets.Clear();
            foreach (var preset in document.Presets)
            {
                Presets.Add(PresetRow.From(this, preset));
            }

            WatchFolders.Clear();
            foreach (var folder in document.WatchFolders)
            {
                WatchFolders.Add(WatchFolderRow.From(this, folder));
            }

            Selected = Presets.FirstOrDefault(p => p.Name == selectedName) ?? Presets.FirstOrDefault();
            _lastSaved = PresetsParser.Serialize(document);
            Error = null;
            SaveStatus = string.Empty;
        }
        finally
        {
            _loading = false;
        }
    }

    private void Save()
    {
        var presets = new List<ConversionPreset>();
        foreach (var row in Presets)
        {
            presets.Add(row.ToPreset(out var problem));
            if (problem is not null)
            {
                Error = problem;
                SaveStatus = "Not saved";
                return;
            }
        }

        var document = new PresetsDocument { Presets = presets, WatchFolders = [.. WatchFolders.Select(w => w.ToWatchFolder())] };

        var result = _config.SavePresets(document);
        if (result.IsSuccess)
        {
            _lastSaved = PresetsParser.Serialize(result.Value!);
            Error = null;
            SaveStatus = "Saved";
        }
        else
        {
            Error = result.Errors[0].Message;
            SaveStatus = "Not saved";
        }
    }
}

/// <summary>One preset as edited on the Presets page; number fields are text so they can be left empty.</summary>
internal sealed partial class PresetRow : ObservableObject
{
    private readonly PresetsViewModel _owner;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesQuality))]
    private string _format = "jpg";

    [ObservableProperty]
    private string _quality = string.Empty;

    [ObservableProperty]
    private string _maxWidth = string.Empty;

    [ObservableProperty]
    private string _maxHeight = string.Empty;

    [ObservableProperty]
    private string _dpi = string.Empty;

    [ObservableProperty]
    private bool _grayscale;

    [ObservableProperty]
    private bool _stripMetadata;

    [ObservableProperty]
    private string _background = string.Empty;

    [ObservableProperty]
    private string _outputFolder = string.Empty;

    [ObservableProperty]
    private string _fileName = string.Empty;

    public PresetRow(PresetsViewModel owner) => _owner = owner;

    /// <summary>Gets the slice subtitle this preset would show, e.g. <c>JPG 82% ≤1920</c>.</summary>
    public string Summary => ToPreset(out _).Summary;

    /// <summary>Gets a value indicating whether the format has a quality setting.</summary>
    public bool UsesQuality => PresetFormats.UsesQuality(Format);

    /// <summary>Creates a row from a preset.</summary>
    /// <param name="owner">The page.</param>
    /// <param name="p">Preset.</param>
    /// <returns>The row.</returns>
    public static PresetRow From(PresetsViewModel owner, ConversionPreset p) => new(owner)
    {
        Name = p.Name,
        Format = PresetFormats.Normalize(p.Format) ?? p.Format,
        Quality = Text(p.Quality),
        MaxWidth = Text(p.MaxWidth),
        MaxHeight = Text(p.MaxHeight),
        Dpi = Text(p.Dpi),
        Grayscale = p.Grayscale,
        StripMetadata = p.StripMetadata,
        Background = p.Background ?? string.Empty,
        OutputFolder = p.OutputFolder ?? string.Empty,
        FileName = p.FileName ?? string.Empty,
    };

    /// <summary>Builds the preset; <paramref name="problem"/> names a number field that is not a whole number.</summary>
    /// <param name="problem">The first problem, or <see langword="null"/>.</param>
    /// <returns>The preset (unparsable numbers left out).</returns>
    public ConversionPreset ToPreset(out string? problem)
    {
        string? first = null;
        int? Number(string text, string field)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (int.TryParse(text.Trim().TrimEnd('%'), NumberStyles.Integer, CultureInfo.CurrentCulture, out var value))
            {
                return value;
            }

            first ??= $"Preset \"{Name}\": {field} must be a whole number (or empty).";
            return null;
        }

        var preset = new ConversionPreset
        {
            Name = Name.Trim(),
            Format = Format,
            Quality = UsesQuality ? Number(Quality, "quality") : null,
            MaxWidth = Number(MaxWidth, "max width"),
            MaxHeight = Number(MaxHeight, "max height"),
            Dpi = Number(Dpi, "DPI"),
            Grayscale = Grayscale,
            StripMetadata = StripMetadata,
            Background = Blank(Background),
            OutputFolder = Blank(OutputFolder),
            FileName = Blank(FileName),
        };
        problem = first;
        return preset;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(Summary) or nameof(UsesQuality)))
        {
            OnPropertyChanged(nameof(Summary));
            _owner.Changed();
        }
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;

    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>One watch folder as edited on the Presets page.</summary>
internal sealed partial class WatchFolderRow : ObservableObject
{
    private readonly PresetsViewModel _owner;

    [ObservableProperty]
    private string _folder = string.Empty;

    [ObservableProperty]
    private string _preset = string.Empty;

    [ObservableProperty]
    private string _moveOriginalsTo = string.Empty;

    [ObservableProperty]
    private bool _paused;

    public WatchFolderRow(PresetsViewModel owner) => _owner = owner;

    /// <summary>Creates a row from a watch folder.</summary>
    /// <param name="owner">The page.</param>
    /// <param name="w">Watch folder.</param>
    /// <returns>The row.</returns>
    public static WatchFolderRow From(PresetsViewModel owner, WatchFolder w) => new(owner)
    {
        Folder = w.Folder,
        Preset = w.Preset,
        MoveOriginalsTo = w.MoveOriginalsTo ?? string.Empty,
        Paused = w.Paused,
    };

    /// <summary>Builds the watch folder.</summary>
    /// <returns>The watch folder.</returns>
    public WatchFolder ToWatchFolder() => new()
    {
        Folder = Folder.Trim(),
        Preset = Preset.Trim(),
        MoveOriginalsTo = string.IsNullOrWhiteSpace(MoveOriginalsTo) ? null : MoveOriginalsTo.Trim(),
        Paused = Paused,
    };

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        _owner.Changed();
    }
}
