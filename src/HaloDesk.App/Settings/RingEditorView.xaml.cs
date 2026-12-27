using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>
/// The Rings page. Code-behind handles view concerns only: drag-and-drop between the palette, the preview and the slice
/// list, the add lists and file pickers, and the icon chooser. Everything else is bound to <see cref="RingEditorViewModel"/>.
/// </summary>
internal sealed partial class RingEditorView : UserControl
{
    private const string FileFilter = "HaloDesk rings (*.json)|*.json";
    private Point? _paletteDragStart;
    private SliceDraft? _shownSlice;

    public RingEditorView() => InitializeComponent();

    /// <summary>Sets the theme of the ring preview (the same colors as the real ring).</summary>
    public HaloDesk.App.Theming.ThemePalette PreviewPalette
    {
        set => Preview.Palette = value;
    }

    private RingEditorViewModel ViewModel => (RingEditorViewModel)DataContext;

    private static T? FindAncestor<T>(DependencyObject? element)
        where T : DependencyObject
    {
        while (element is not null and not T)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element as T;
    }

    private void OnPreviewActionDropped(object? sender, (string ActionId, int? Index) e) => ViewModel.DropAction(e.ActionId, e.Index);

    private void OnPreviewSliceMoved(object? sender, (int From, int To) e) => ViewModel.MoveSlice(e.From, e.To);

    private void OnPaletteMouseDown(object sender, MouseButtonEventArgs e) => _paletteDragStart = e.GetPosition(Palette);

    private void OnPaletteMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _paletteDragStart is not { } start)
        {
            return;
        }

        var p = e.GetPosition(Palette);
        if (Math.Abs(p.X - start.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(p.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext is PaletteEntry entry)
        {
            _paletteDragStart = null;
            DragDrop.DoDragDrop(Palette, new DataObject(RingPreview.ActionFormat, entry.Id), DragDropEffects.Copy);
        }
    }

    private void OnPaletteDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext is PaletteEntry entry)
        {
            ViewModel.AddPaletteActionCommand.Execute(entry);
        }
    }

    private void OnSliceListDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(RingPreview.ActionFormat) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnSliceListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(RingPreview.ActionFormat) is not string actionId)
        {
            return;
        }

        // Dropped on a row: replace that slice; on the empty area below the rows: add.
        int? index = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) is { } item ? SliceList.ItemContainerGenerator.IndexFromContainer(item) : null;
        ViewModel.DropAction(actionId, index);
        e.Handled = true;
    }

    /// <summary>Another slice was chosen: its settings must not stay hidden below the ring.</summary>
    private void OnSliceDetailsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ViewModel.SelectedSlice is { } slice && !ReferenceEquals(slice, _shownSlice))
        {
            _shownSlice = slice;
            SliceDetails.BringIntoView();
        }
    }

    private static FieldDraft Field(object sender) => (FieldDraft)((FrameworkElement)sender).DataContext;

    private void OnRingAppsOpened(object? sender, EventArgs e) => ViewModel.ListRingApps(); // apps may have been opened or closed since

    private void OnRingAppChosen(object? sender, EventArgs e)
    {
        if (Take((ComboBox)sender!) is FieldChoice app)
        {
            ViewModel.AddProcess(app.Value);
        }
    }

    private void OnFileKindChosen(object? sender, EventArgs e)
    {
        var box = (ComboBox)sender!;
        var index = box.SelectedIndex;
        if (Take(box) is not null)
        {
            ViewModel.AddExtensions(RingWords.FileChoices[index].Extensions);
        }
    }

    /// <summary>These lists add what is chosen and are then empty again.</summary>
    private static object? Take(ComboBox box)
    {
        var chosen = box.SelectedItem;
        box.SelectedIndex = -1;
        return chosen;
    }

    private void OnBrowseApp(object sender, RoutedEventArgs e) => BrowseFile(Field(sender), "Choose a program", "Programs (*.exe)|*.exe|All files (*.*)|*.*");

    private void OnBrowseFile(object sender, RoutedEventArgs e) => BrowseFile(Field(sender), "Choose a file", "All files (*.*)|*.*");

    private void BrowseFile(FieldDraft field, string title, string filter)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            field.Value = dialog.FileName;
        }
    }

    private void OnBrowseFolder(object sender, RoutedEventArgs e)
    {
        var field = Field(sender);
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            field.Value = dialog.FolderName;
        }
    }

    private void OnPickIcon(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedSlice is { } slice)
        {
            new IconPicker((UIElement)sender, slice).IsOpen = true;
        }
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import rings", Filter = FileFilter };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        string message;
        try
        {
            message = ViewModel.Import(dialog.FileName);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            message = $"Could not read the file: {ex.Message}";
        }

        MessageBox.Show(Window.GetWindow(this), message, "HaloDesk", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnExportRing(object sender, RoutedEventArgs e) => Export(all: false);

    private void OnExportAll(object sender, RoutedEventArgs e) => Export(all: true);

    private void Export(bool all)
    {
        var name = all ? "HaloDesk rings" : ViewModel.SelectedRing?.Name ?? "ring";
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = all ? "Export all rings" : "Export ring",
            Filter = FileFilter,
            FileName = string.Concat(name.Split(System.IO.Path.GetInvalidFileNameChars())) + ".json",
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            ViewModel.Export(dialog.FileName, all);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(Window.GetWindow(this), $"Could not write the file: {ex.Message}", "HaloDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
