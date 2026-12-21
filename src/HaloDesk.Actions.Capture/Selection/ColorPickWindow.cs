using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Core.Imaging;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Capture.Selection;

/// <summary>
/// Covers one monitor with its part of the frozen screenshot and, while the pointer is on this monitor, shows a magnifier with
/// the pixel grid and the color's hex value next to it. View only: <see cref="ColorPicker"/> owns the result.
/// </summary>
internal sealed class ColorPickWindow : Window
{
    /// <summary>Screen pixels shown across the magnifier (odd, so one pixel sits in the middle).</summary>
    private const int Zoomed = 15;

    /// <summary>Magnifier size in DIPs.</summary>
    private const double LoupeSize = 150;

    private const string Hint = "Click to copy a color   ·   Esc: cancel";

    private readonly ColorPicker _picker;
    private readonly MonitorInfo _monitor;
    private readonly Canvas _root = new() { ClipToBounds = true };
    private readonly Image _image;
    private readonly ImageBrush _zoom;
    private readonly Border _loupe;
    private readonly Rectangle _swatch;
    private readonly TextBlock _value;
    private readonly Border _hint;
    private double _scale = 1;

    public ColorPickWindow(ColorPicker picker, MonitorInfo monitor, BitmapSource screenshot, EditorPalette palette)
    {
        _picker = picker;
        _monitor = monitor;

        Title = "HaloDesk color picker";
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

        _zoom = new ImageBrush(screenshot) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
        var zoomed = new Rectangle { Width = LoupeSize, Height = LoupeSize, Fill = _zoom };
        RenderOptions.SetBitmapScalingMode(zoomed, BitmapScalingMode.NearestNeighbor);
        var cell = LoupeSize / Zoomed;
        var center = new Rectangle { Width = cell + 2, Height = cell + 2, Stroke = Brushes.White, StrokeThickness = 1 };
        Canvas.SetLeft(center, (LoupeSize - cell) / 2 - 1);
        Canvas.SetTop(center, (LoupeSize - cell) / 2 - 1);
        var centerShadow = new Rectangle { Width = cell + 4, Height = cell + 4, Stroke = Brushes.Black, StrokeThickness = 1 };
        Canvas.SetLeft(centerShadow, (LoupeSize - cell) / 2 - 2);
        Canvas.SetTop(centerShadow, (LoupeSize - cell) / 2 - 2);
        var lens = new Canvas { Width = LoupeSize, Height = LoupeSize, ClipToBounds = true };
        lens.Children.Add(zoomed);
        lens.Children.Add(centerShadow);
        lens.Children.Add(center);

        _swatch = new Rectangle { Width = 16, Height = 16, Stroke = palette.Border, StrokeThickness = 1, Margin = new Thickness(0, 0, 8, 0) };
        _value = new TextBlock { Foreground = palette.Text, FontSize = 13, FontFamily = new FontFamily("Cascadia Mono, Consolas"), VerticalAlignment = VerticalAlignment.Center };
        var label = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6) };
        label.Children.Add(_swatch);
        label.Children.Add(_value);

        var stack = new StackPanel();
        stack.Children.Add(new Border { Child = lens, CornerRadius = new CornerRadius(6), ClipToBounds = true });
        stack.Children.Add(label);
        _loupe = new Border
        {
            Background = palette.Surface,
            BorderBrush = palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            Child = stack,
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
        _root.Children.Add(_hint);
        _root.Children.Add(_loupe);
        Canvas.SetLeft(_image, 0);
        Canvas.SetTop(_image, 0);
        Content = _root;

        // Sized for the monitor's scale from the start: WPF reports 100 % until it knows the window's monitor.
        _scale = monitor.Scale;
        UpdateLayoutForDpi();
        Loaded += (_, _) => UpdateLayoutForDpi();
        SizeChanged += (_, _) => UpdateLayoutForDpi();
        DpiChanged += (_, _) =>
        {
            Windows?.SetBounds(new WindowInteropHelper(this).Handle, _monitor.Bounds, topmost: true);
            UpdateLayoutForDpi();
        };
        Deactivated += (_, _) => _picker.OnWindowDeactivated();
        _picker.PointerMoved += OnPointerMoved;
        Closed += (_, _) => _picker.PointerMoved -= OnPointerMoved;
    }

    /// <summary>Gets or sets the window helpers used to keep the window exactly on its monitor.</summary>
    public IWindowService? Windows { get; set; }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _picker.OnPointerMoved();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _picker.Pick();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        _picker.Cancel();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Escape:
                _picker.Cancel();
                e.Handled = true;
                break;
            case Key.Enter or Key.Space:
                _picker.Pick();
                e.Handled = true;
                break;
        }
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
        _hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(_hint, (_image.Width - _hint.DesiredSize.Width) / 2);
        Canvas.SetTop(_hint, 24);
        OnPointerMoved(this, EventArgs.Empty);
    }

    private void OnPointerMoved(object? sender, EventArgs e)
    {
        var p = _picker.Pointer();
        if (!_monitor.Bounds.Contains(p))
        {
            _loupe.Visibility = Visibility.Collapsed;
            return;
        }

        // The slice is at 96 DPI, so brush units are physical pixels of this monitor.
        var localX = p.X - _monitor.Bounds.Left;
        var localY = p.Y - _monitor.Bounds.Top;
        _zoom.Viewbox = new Rect(localX - (Zoomed / 2), localY - (Zoomed / 2), Zoomed, Zoomed);

        var argb = _picker.ColorUnderPointer();
        _swatch.Fill = new SolidColorBrush(Color.FromRgb((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        _value.Text = ColorText.Format(argb, "hex");

        _loupe.Visibility = Visibility.Visible;
        _loupe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _loupe.DesiredSize;
        var x = (localX / _scale) + 24;
        var y = (localY / _scale) + 24;
        if (x + size.Width > _image.Width)
        {
            x = (localX / _scale) - 24 - size.Width;
        }

        if (y + size.Height > _image.Height)
        {
            y = (localY / _scale) - 24 - size.Height;
        }

        Canvas.SetLeft(_loupe, Math.Max(0, x));
        Canvas.SetTop(_loupe, Math.Max(0, y));
    }
}
