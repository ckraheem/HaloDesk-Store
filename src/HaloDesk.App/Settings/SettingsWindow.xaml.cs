using System.ComponentModel;
using System.Windows;
using HaloDesk.App.Theming;
using HaloDesk.Core.Config;

namespace HaloDesk.App.Settings;

/// <summary>The Settings window. Code-behind only shows file and folder pickers and asks about unsaved rings on close.</summary>
internal sealed partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>
    /// Follows the theme setting with WPF's Fluent styles (light, dark or the Windows app theme) and draws the ring preview in
    /// the ring's own colors.
    /// </summary>
    /// <param name="settings">Current settings.</param>
    public void ApplyTheme(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        FluentTheme.Apply(this, settings);
        RingEditor.PreviewPalette = ThemePalette.Resolve(settings);
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (!_viewModel.Rings.IsDirty)
        {
            return;
        }

        var answer = MessageBox.Show(
            this,
            "Save your changes to the rings?",
            "HaloDesk",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Yes);
        switch (answer)
        {
            case MessageBoxResult.Yes when _viewModel.Rings.SaveCommand.CanExecute(null):
                _viewModel.Rings.SaveCommand.Execute(null);
                break;
            case MessageBoxResult.Yes:
                MessageBox.Show(this, "The rings have problems that must be fixed first; they are listed on the Rings page.", "HaloDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Cancel = true;
                break;
            case MessageBoxResult.No:
                _viewModel.Rings.RevertCommand.Execute(null);
                break;
            default:
                e.Cancel = true;
                break;
        }
    }

    private void OnSaveAiKey(object sender, RoutedEventArgs e)
    {
        if (AiKeyBox.Password.Length > 0)
        {
            _viewModel.SaveAiKey(AiKeyBox.Password);
            AiKeyBox.Clear();
        }
    }

    private void OnRemoveAiKey(object sender, RoutedEventArgs e)
    {
        _viewModel.SaveAiKey(string.Empty);
        AiKeyBox.Clear();
    }

    private void OnBrowseCaptureFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Screenshot folder" };
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.CaptureFolder = dialog.FolderName;
        }
    }

    private void OnBrowseProjectFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Fallback project folder for the Dev ring" };
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.ProjectFolder = dialog.FolderName;
        }
    }

    private void OnAddProjectRoot(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "A folder that holds your repositories" };
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.AddProjectRoot(dialog.FolderName);
        }
    }

    private void OnBrowsePresetFolder(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Presets.Selected is { } preset)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = $"Where \"{preset.Name}\" saves its output" };
            if (dialog.ShowDialog(this) == true)
            {
                preset.OutputFolder = dialog.FolderName;
            }
        }
    }

    private void OnBrowseWatchFolder(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is WatchFolderRow row)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Folder to watch" };
            if (dialog.ShowDialog(this) == true)
            {
                row.Folder = dialog.FolderName;
            }
        }
    }

    private void OnBrowseFfmpeg(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Find ffmpeg.exe", Filter = "ffmpeg.exe|ffmpeg.exe|Programs (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.FfmpegPath = dialog.FileName;
        }
    }
}
