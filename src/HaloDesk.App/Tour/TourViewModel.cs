using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Tour;

/// <summary>The three-page first-run tour: the hotkey, context rings, and where the settings are.</summary>
internal sealed partial class TourViewModel : ObservableObject
{
    /// <summary>Number of pages.</summary>
    public const int PageCount = 3;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFirst), nameof(IsLast), nameof(NextText), nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    private int _page;

    public TourViewModel(AppSettings settings, RingsDocument rings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(rings);
        Hotkey = settings.Hotkey;
        ClipboardHotkey = string.IsNullOrWhiteSpace(settings.ClipboardHotkey) ? null : settings.ClipboardHotkey;
        MouseNote = settings.MouseTrigger == MouseTriggers.Middle
            ? "You can also hold the middle mouse button."
            : "Prefer the mouse? Turn on \"hold the middle button\" in Settings.";
        var draft = RingsDraft.From(rings);
        DefaultSlices = draft.Rings.FirstOrDefault(r => r.Name == RingDefinition.DefaultName)?.Slices ?? [];
    }

    /// <summary>Raised when the tour is finished or closed; <see langword="true"/> asks to open Settings.</summary>
    public event EventHandler<bool>? Finished;

    /// <summary>Gets the ring hotkey.</summary>
    public string Hotkey { get; }

    /// <summary>Gets the Clipboard ring hotkey, if set.</summary>
    public string? ClipboardHotkey { get; }

    /// <summary>Gets a line about the mouse trigger.</summary>
    public string MouseNote { get; }

    /// <summary>Gets the default ring's slices for the preview.</summary>
    public ObservableCollection<SliceDraft> DefaultSlices { get; }

    /// <summary>Gets a value indicating whether the first page is shown.</summary>
    public bool IsFirst => Page == 0;

    /// <summary>Gets a value indicating whether the last page is shown.</summary>
    public bool IsLast => Page == PageCount - 1;

    /// <summary>Gets the text of the forward button.</summary>
    public string NextText => IsLast ? "Done" : "Next";

    /// <summary>Gets "1 of 3" and so on.</summary>
    public string PageText => $"{Page + 1} of {PageCount}";

    [RelayCommand]
    private void Next()
    {
        if (IsLast)
        {
            Finished?.Invoke(this, false);
        }
        else
        {
            Page++;
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => Page--;

    private bool CanGoBack() => Page > 0;

    [RelayCommand]
    private void OpenSettings() => Finished?.Invoke(this, true);
}
