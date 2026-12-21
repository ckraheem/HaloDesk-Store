using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using H.NotifyIcon.Core;

namespace HaloDesk.App.Tray;

/// <summary>Creates the notification-area icon and its menu: Open settings, Pause HaloDesk, Exit.</summary>
internal sealed class TrayIconHost : IDisposable
{
    private readonly TrayViewModel _viewModel;
    private TaskbarIcon? _icon;

    public TrayIconHost(TrayViewModel viewModel) => _viewModel = viewModel;

    /// <summary>Creates the icon. Call once on the UI thread.</summary>
    public void Initialize()
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "Open settings", Command = _viewModel.OpenSettingsCommand });
        var pause = new MenuItem { Header = "Pause HaloDesk", IsCheckable = true };
        pause.SetBinding(MenuItem.IsCheckedProperty, new Binding(nameof(TrayViewModel.IsPaused)) { Source = _viewModel, Mode = BindingMode.TwoWay });
        menu.Items.Add(pause);
        menu.Items.Add(new MenuItem { Header = "Clear clipboard history", Command = _viewModel.ClearClipboardCommand });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Show the tour", Command = _viewModel.ShowTourCommand });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Exit", Command = _viewModel.ExitCommand });

        _icon = new TaskbarIcon
        {
            ToolTipText = "HaloDesk",
            ContextMenu = menu,
            LeftClickCommand = _viewModel.OpenSettingsCommand,
            NoLeftClickDelay = true,
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/HaloDesk.ico", UriKind.Absolute)),
        };

        // Efficiency mode lowers process priority, which would slow the ring; keep it off.
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    /// <summary>Shows a balloon/toast from the tray icon.</summary>
    /// <param name="title">Title.</param>
    /// <param name="message">Message.</param>
    public void ShowWarning(string title, string message) =>
        _icon?.ShowNotification(title, message, NotificationIcon.Warning);

    /// <summary>Updates the tooltip, e.g. to show the paused state.</summary>
    /// <param name="text">Tooltip text.</param>
    public void SetToolTip(string text)
    {
        if (_icon is not null)
        {
            _icon.ToolTipText = text;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _icon?.Dispose();
}
