using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HaloDesk.UI.Rings;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>One slice of the editor's tool ring: a command or a nested ring.</summary>
/// <param name="Title">Label.</param>
/// <param name="Glyph">Segoe Fluent Icons glyph.</param>
/// <param name="Shortcut">Keyboard shortcut shown in the tooltip.</param>
/// <param name="Command">Command, or <see langword="null"/> for a nested ring.</param>
/// <param name="Children">Nested slices.</param>
internal sealed record ToolRingItem(string Title, string Glyph, string Shortcut, EditorCommand? Command, IReadOnlyList<ToolRingItem>? Children = null)
{
    /// <summary>Gets the editor's ring: 8 slices, with Shapes and Done as nested rings.</summary>
    public static IReadOnlyList<ToolRingItem> Root { get; } =
    [
        new("Crop", "", "C", EditorCommand.Crop),
        new("Text", "", "T", EditorCommand.Text),
        new("Shapes", "", string.Empty, null,
        [
            new("Rectangle", "", "R", EditorCommand.Rectangle),
            new("Arrow", "", "A", EditorCommand.Arrow),
            new("Ellipse", "", "E", EditorCommand.Ellipse),
        ]),
        new("Pen", "", "P", EditorCommand.Pen),
        new("Highlight", "", "H", EditorCommand.Highlight),
        new("Blur", "", "B", EditorCommand.Blur),
        new("Rotate", "", "Ctrl+R", EditorCommand.Rotate),
        new("Done", "", string.Empty, null,
        [
            new("Copy", "", "Enter", EditorCommand.Copy),
            new("Save", "", "Ctrl+S", EditorCommand.Save),
            new("Save as", "", "Ctrl+Shift+S", EditorCommand.SaveAs),
            new("Open folder", "", string.Empty, EditorCommand.OpenFolder),
        ]),
    ];
}

/// <summary>
/// The editor's radial tool ring, opened at the pointer: the same <see cref="HaloRing"/> as the main overlay, a little smaller.
/// The center goes back a level or closes. Keys: 1–8 pick a slice, arrows move, Enter picks, Backspace goes back, Esc closes.
/// </summary>
internal sealed class ToolRing : Grid
{
    /// <summary>Ring diameter in DIPs.</summary>
    public const double SizeDips = 280;

    private readonly Stack<IReadOnlyList<ToolRingItem>> _parents = new();
    private readonly HaloRing _ring = new() { TrackMouse = true };
    private IReadOnlyList<ToolRingItem> _current = ToolRingItem.Root;
    private Func<EditorCommand, bool> _isActive = _ => false;

    public ToolRing()
    {
        Width = Height = SizeDips;
        Visibility = Visibility.Collapsed;
        _ring.LayoutTransform = new ScaleTransform(SizeDips / HaloRing.Size, SizeDips / HaloRing.Size);
        _ring.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Direction = 270, Opacity = 0.3 };
        _ring.SliceInvoked += (_, slot) => PickIndex(slot);
        _ring.CenterInvoked += (_, _) => GoBack();
        Children.Add(_ring);
    }

    /// <summary>Raised when a command slice is picked; the ring has closed by then.</summary>
    public event EventHandler<EditorCommand>? CommandPicked;

    /// <summary>Raised when the ring closes without a pick.</summary>
    public event EventHandler? Dismissed;

    /// <summary>Gets a value indicating whether the ring is visible.</summary>
    public bool IsShown => Visibility == Visibility.Visible;

    /// <summary>Opens the top level.</summary>
    /// <param name="palette">Theme.</param>
    /// <param name="isActive">Whether a command is the current tool (its slice is marked).</param>
    /// <param name="animate">Whether slices pop in (false: reduce motion).</param>
    public void Open(EditorPalette palette, Func<EditorCommand, bool> isActive, bool animate = true)
    {
        ArgumentNullException.ThrowIfNull(palette);
        _isActive = isActive;
        _parents.Clear();
        _ring.Animate = animate;
        _ring.SetColors(palette.RingColors);
        _ring.ClearPointer();
        ShowLevel(ToolRingItem.Root, "Tools");
        Visibility = Visibility.Visible;
        _ring.PlayEntrance();
    }

    /// <summary>Closes the ring.</summary>
    public void Close()
    {
        if (!IsShown)
        {
            return;
        }

        Visibility = Visibility.Collapsed;
        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Handles a key while the ring is open.</summary>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> if handled.</returns>
    public bool HandleKey(Key key)
    {
        switch (key)
        {
            case Key.Escape:
                Close();
                return true;
            case Key.Back:
                GoBack();
                return true;
            case Key.Right or Key.Down:
                _ring.Step(+1);
                return true;
            case Key.Left or Key.Up:
                _ring.Step(-1);
                return true;
            case Key.Enter or Key.Space when _ring.Current is { } slot:
                return PickIndex(slot);
            case >= Key.D1 and <= Key.D8:
                return PickIndex(key - Key.D1);
            case >= Key.NumPad1 and <= Key.NumPad8:
                return PickIndex(key - Key.NumPad1);
            default:
                return false;
        }
    }

    private bool PickIndex(int index)
    {
        if (index < 0 || index >= _current.Count)
        {
            return false;
        }

        var item = _current[index];
        if (item.Children is { } children)
        {
            _parents.Push(_current);
            ShowLevel(children, item.Title);
            return true;
        }

        Visibility = Visibility.Collapsed;
        CommandPicked?.Invoke(this, item.Command!.Value);
        return true;
    }

    private void GoBack()
    {
        if (_parents.TryPop(out var parent))
        {
            ShowLevel(parent, _parents.Count == 0 ? "Tools" : "Back");
        }
        else
        {
            Close();
        }
    }

    private void ShowLevel(IReadOnlyList<ToolRingItem> items, string title)
    {
        _current = items;
        var slices = items.Select((item, i) => new RingSlice(
            i + 1,
            item.Title,
            item.Glyph,
            Hint: item.Children is not null ? "Rest here to open" : string.IsNullOrEmpty(item.Shortcut) ? $"Press {i + 1}" : $"Shortcut {item.Shortcut}",
            IsSubmenu: item.Children is not null,
            IsActive: item.Command is { } command && _isActive(command))).ToList();
        _ring.SetSlices(slices, nested: _parents.Count > 0, playEntrance: IsShown);
        _ring.SetCenter(title, _parents.Count > 0 ? "Backspace goes back" : "Esc to close");
    }
}
