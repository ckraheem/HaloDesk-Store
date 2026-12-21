using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HaloDesk.App.Tray;

/// <summary>Tray menu commands. The shell subscribes to the requests.</summary>
internal sealed partial class TrayViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isPaused;

    public event EventHandler? OpenSettingsRequested;

    public event EventHandler? ExitRequested;

    public event EventHandler? ClearClipboardRequested;

    /// <summary>Raised by "Show the tour".</summary>
    public event EventHandler? ShowTourRequested;

    public event EventHandler<bool>? PauseChanged;

    [RelayCommand]
    private void OpenSettings() => OpenSettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ClearClipboard() => ClearClipboardRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ShowTour() => ShowTourRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    partial void OnIsPausedChanged(bool value) => PauseChanged?.Invoke(this, value);
}
