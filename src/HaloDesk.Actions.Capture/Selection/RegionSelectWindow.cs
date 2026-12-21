using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Core.Platform;
using CoreRect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Capture.Selection;

/// <summary>
/// Covers one monitor with its part of the frozen screenshot, dims everything outside the selection and shows the selection's
/// size in pixels. View only: the <see cref="RegionSelector"/> owns the selection.
/// </summary>
internal sealed class RegionSelectWindow : Window
{
    private const string Hint = "Drag to select an area   ·   Enter: whole screen   ·   Esc: cancel";

    private static readonly Brush DimBrush = Frozen(Color.FromArgb(0x80, 0, 0, 0));

    private readonly RegionSelector _selector;
    private readonly MonitorInfo _monitor;
    private readonly Canvas _root = new() { ClipToBounds = true };
    private readonly Image _image;
    private readonly Path _dim = new() { Fill = DimBrush, IsHitTestVisible = false };
    private readonly Rectangle _border;
    private readonly Border _label;
    private readonly TextBlock _labelText;
    private readonly Border _hint;
    private double _scale = 1;

    public RegionSelectWindow(RegionSelector selector, MonitorInfo monitor, BitmapSource screenshot, EditorPalette palette)
    {
        _selector = selector;
        _monitor = monitor;

        Title = "HaloDesk region capture";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        UseLayoutRounding = true;

        _image = new Image { Source = screenshot, Stretch = Stretch.Fill, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);
        _border = new Rectangle { Stroke = palette.Accent, IsHitTestVisible = false, Visibility = Visibility.Collapsed, SnapsToDevicePixels = true };
        _labelText = new TextBlock { Foreground = palette.Text, FontSize = 12 };
        _label = new Border
        {
            Background = palette.Surface,
            BorderBrush = palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = _labelText,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _hint = new Border
        {
            Background = palette.Surface,
            BorderBrush = palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 6, 12, 6),
            Child = new TextBlock { Text = Hint, Foreground = palette.Text, FontSize = 13 },
            IsHitTestVisible = false,
        };

        _root.Children.Add(_image);
        _root.Children.Add(_dim);
        _root.Children.Add(_border);
        _root.Children.Add(_label);
        _root.Children.Add(_hint);
        Canvas.SetLeft(_image, 0);
        Canvas.SetTop(_image, 0);
        Content = _root;

        // Sized for the monitor's scale from the start: until WPF knows which monitor the window is on it reports 100 %,
        // and a picture laid out then is 1.5 times too big at 150 %.
        _scale = monitor.Scale;
        UpdateLayoutForDpi();
        Loaded += (_, _) => UpdateLayoutForDpi();
        SizeChanged += (_, _) => UpdateLayoutForDpi();
        DpiChanged += OnDpiChanged;
        Deactivated += (_, _) => _selector.OnWindowDeactivated();
        _selector.SelectionChanged += OnSelectionChanged;
        Closed += (_, _) => _selector.SelectionChanged -= OnSelectionChanged;
    }

    /// <summary>Gets or sets the window helpers used to keep the window exactly on its monitor.</summary>
    public IWindowService? Windows { get; set; }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        _selector.BeginDrag();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_selector.IsDragging)
        {
            _selector.ContinueDrag();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
        _selector.EndDrag();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        _selector.Cancel();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Escape:
                _selector.Cancel();
                e.Handled = true;
                break;
            case Key.Enter:
                _selector.SelectMonitorUnderCursor();
                e.Handled = true;
                break;
        }
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnDpiChanged(object sender, DpiChangedEventArgs e)
    {
        // WPF resizes the window to the new monitor's suggested rectangle; put it back exactly over its monitor.
        Windows?.SetBounds(new WindowInteropHelper(this).Handle, _monitor.Bounds, topmost: true);
        UpdateLayoutForDpi();
    }

    private void UpdateLayoutForDpi()
    {
        // The window's real scale once it has one (it is on its monitor by then); the monitor's scale before that.
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target && target.TransformToDevice.M11 > 0)
        {
            _scale = target.TransformToDevice.M11;
        }

        _root.Width = _monitor.Bounds.Width / _scale;
        _root.Height = _monitor.Bounds.Height / _scale;
        _image.Width = _monitor.Bounds.Width / _scale;
        _image.Height = _monitor.Bounds.Height / _scale;
        _border.StrokeThickness = Math.Max(1, Math.Round(_scale)) / _scale; // A whole number of physical pixels.

        _hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(_hint, (_image.Width - _hint.DesiredSize.Width) / 2);
        Canvas.SetTop(_hint, 24);
        OnSelectionChanged(this, EventArgs.Empty);
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        var whole = new Rect(0, 0, _image.Width, _image.Height);
        var selection = _selector.Selection;
        _hint.Visibility = selection.IsEmpty ? Visibility.Visible : Visibility.Collapsed;

        var local = selection.Intersect(_monitor.Bounds);
        if (local.IsEmpty)
        {
            _dim.Data = new RectangleGeometry(whole);
            _border.Visibility = Visibility.Collapsed;
        }
        else
        {
            var r = ToLocal(local);
            _dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(whole), new RectangleGeometry(r));
            _border.Visibility = Visibility.Visible;
            _border.Width = r.Width;
            _border.Height = r.Height;
            Canvas.SetLeft(_border, r.X);
            Canvas.SetTop(_border, r.Y);
        }

        if (_selector.ShowsLabel(_monitor))
        {
            _labelText.Text = string.Create(CultureInfo.InvariantCulture, $"{selection.Width} × {selection.Height}");
            _label.Visibility = Visibility.Visible;
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var corner = ToLocal(new CoreRect(selection.Left, selection.Top, 1, 1));

            // Above the selection when there is room, otherwise just inside it.
            var top = corner.Y - _label.DesiredSize.Height - 6;
            Canvas.SetLeft(_label, Math.Clamp(corner.X, 0, Math.Max(0, _image.Width - _label.DesiredSize.Width)));
            Canvas.SetTop(_label, top >= 0 ? top : corner.Y + 6);
        }
        else
        {
            _label.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Converts physical virtual-screen pixels to this window's DIPs.</summary>
    private Rect ToLocal(CoreRect r) =>
        new((r.Left - _monitor.Bounds.Left) / _scale, (r.Top - _monitor.Bounds.Top) / _scale, r.Width / _scale, r.Height / _scale);
}
