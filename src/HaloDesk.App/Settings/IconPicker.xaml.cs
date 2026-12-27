using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>All Windows icons to pick from, with a search, so nobody has to know icon codes.</summary>
internal sealed partial class IconPicker : Popup
{
    private const int Columns = 10;
    private readonly SliceDraft _slice;

    /// <summary>Initializes a new instance of the <see cref="IconPicker"/> class.</summary>
    /// <param name="target">The button it opens under.</param>
    /// <param name="slice">The slice that gets the icon.</param>
    public IconPicker(UIElement target, SliceDraft slice)
    {
        _slice = slice;
        InitializeComponent();
        PlacementTarget = target;
        Show(string.Empty);
        Opened += (_, _) => Search.Focus();
        PreviewKeyDown += (_, e) => IsOpen = IsOpen && e.Key != Key.Escape;
    }

    private void Show(string text)
    {
        var icons = SliceIcons.Find(text);
        Rows.ItemsSource = icons.Chunk(Columns).ToList();
        SearchHint.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Summary.Text = text.Length == 0 ? string.Create(CultureInfo.CurrentCulture, $"All {icons.Count:N0} Windows icons, the most useful first")
            : icons.Count == 0 ? "No icon has this name. Try another word."
            : string.Create(CultureInfo.CurrentCulture, $"{icons.Count:N0} found");
    }

    private void Choose(string glyph)
    {
        _slice.Icon = glyph;
        IsOpen = false;
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => Show(Search.Text);

    private void OnUsual(object sender, RoutedEventArgs e) => Choose(string.Empty);

    private void OnPick(object sender, RoutedEventArgs e) => Choose(((SliceIcon)((FrameworkElement)sender).DataContext).Glyph);
}
