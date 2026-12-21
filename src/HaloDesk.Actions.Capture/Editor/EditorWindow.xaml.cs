using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using HaloDesk.Core.Platform;
using CoreRect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>
/// The annotation editor. Code-behind is limited to view concerns: zoom, pointer gestures for the drawing tools, the tool ring and
/// keyboard routing. Every change to the screenshot goes through <see cref="EditorViewModel"/>.
/// </summary>
internal sealed partial class EditorWindow : Window
{
    /// <summary>Space reserved for the window frame and bottom bar when sizing the window, in DIPs.</summary>
    private static readonly Size ChromeDips = new(32, 44 + 48);

    private readonly EditorViewModel _viewModel;
    private readonly EditorPalette _palette;
    private readonly IWindowService _windows;
    private Point? _dragStart;
    private TextBox? _textBox;
    private Point _textOrigin;
    private bool _closeConfirmed;
    private CoreRect? _placement;

    public EditorWindow(EditorViewModel viewModel, EditorPalette palette, IWindowService windows)
    {
        _viewModel = viewModel;
        _palette = palette;
        _windows = windows;
        InitializeComponent();
        DataContext = viewModel;

        Resources["Editor.Surface"] = palette.Surface;
        Resources["Editor.SurfaceAlt"] = palette.SurfaceAlt;
        Resources["Editor.Border"] = palette.Border;
        Resources["Editor.Text"] = palette.Text;
        Resources["Editor.Hover"] = palette.Hover;
        Resources["Editor.Accent"] = palette.Accent;

        BuildSwatches();
        Document.State = viewModel.State;
        ApplyTool();

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.CloseRequested += (_, _) =>
        {
            _closeConfirmed = true;
            Close();
        };

        Viewport.SizeChanged += (_, _) => UpdateZoom();
        DpiChanged += OnDpiChanged;
        ContentRendered += (_, _) => _placement = null;
        Surface.MouseLeftButtonDown += OnSurfaceMouseDown;
        Surface.MouseMove += OnSurfaceMouseMove;
        Surface.MouseLeftButtonUp += OnSurfaceMouseUp;
        Ink.StrokeCollected += OnStrokeCollected;
        RingLayer.MouseLeftButtonDown += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, RingLayer))
            {
                Ring.Close();
            }
        };
        Ring.CommandPicked += async (_, command) =>
        {
            RingLayer.Visibility = Visibility.Collapsed;
            await ExecuteAsync(command, fromDone: true).ConfigureAwait(true);
        };
        Ring.Dismissed += (_, _) => RingLayer.Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows the editor centered on <paramref name="monitor"/>'s work area, sized to show the screenshot at 100 % if it fits.</summary>
    /// <param name="monitor">Monitor the screenshot came from.</param>
    public void ShowOn(MonitorInfo monitor)
    {
        var work = monitor.WorkArea.IsEmpty ? monitor.Bounds : monitor.WorkArea;
        var scale = monitor.Scale;
        var width = (int)Math.Min(work.Width * 0.9, Math.Max(MinWidth * scale, _viewModel.State.Width + (ChromeDips.Width * scale)));
        var height = (int)Math.Min(work.Height * 0.9, Math.Max(MinHeight * scale, _viewModel.State.Height + (ChromeDips.Height * scale)));
        _placement = new CoreRect(work.Left + ((work.Width - width) / 2), work.Top + ((work.Height - height) / 2), width, height);

        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        _windows.SetDarkTitleBar(hwnd, _palette.IsDark);
        _windows.SetBounds(hwnd, _placement.Value, topmost: false);
        Show();
        _windows.SetBounds(hwnd, _placement.Value, topmost: false);
        Activate();
        _windows.BringToForeground(hwnd);
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        CommitText();
        if (!_closeConfirmed && _viewModel.HasUnsavedChanges)
        {
            var answer = MessageBox.Show(
                this,
                "Discard this screenshot? Your changes have not been copied or saved.",
                "HaloDesk",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            e.Cancel = answer != MessageBoxResult.Yes;
        }

        base.OnClosing(e);
    }

    /// <inheritdoc />
    protected override async void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (Ring.IsShown)
        {
            e.Handled = Ring.HandleKey(e.Key == Key.System ? e.SystemKey : e.Key);
            return;
        }

        if (_textBox is not null && _textBox.IsKeyboardFocusWithin)
        {
            return; // The text box handles its own keys (Enter commits, Esc cancels).
        }

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        EditorCommand? command = e.Key switch
        {
            Key.Z when ctrl && shift => EditorCommand.Redo,
            Key.Z when ctrl => EditorCommand.Undo,
            Key.Y when ctrl => EditorCommand.Redo,
            Key.C when ctrl => EditorCommand.Copy,
            Key.S when ctrl && shift => EditorCommand.SaveAs,
            Key.S when ctrl => EditorCommand.Save,
            Key.R when ctrl => EditorCommand.Rotate,
            _ when ctrl || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) => null,
            Key.C => EditorCommand.Crop,
            Key.T => EditorCommand.Text,
            Key.R => EditorCommand.Rectangle,
            Key.A => EditorCommand.Arrow,
            Key.E => EditorCommand.Ellipse,
            Key.P => EditorCommand.Pen,
            Key.H => EditorCommand.Highlight,
            Key.B => EditorCommand.Blur,
            _ => null,
        };

        if (command is { } c)
        {
            e.Handled = true;

            // Shortcuts keep the editor open; the ring's Done slices and Enter close it.
            await ExecuteAsync(c, fromDone: false).ConfigureAwait(true);
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                await ExecuteAsync(EditorCommand.Copy, fromDone: true).ConfigureAwait(true);
                break;
            case Key.Space:
                e.Handled = true;
                OpenRing(Mouse.GetPosition(this));
                break;
            case Key.Escape:
                e.Handled = true;
                if (_dragStart is not null)
                {
                    CancelDrag();
                }
                else
                {
                    Close();
                }

                break;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (!Ring.IsShown)
        {
            OpenRing(e.GetPosition(this));
            e.Handled = true;
        }
    }

    private static Int32Rect ToPixelRect(Point a, Point b)
    {
        var left = (int)Math.Floor(Math.Min(a.X, b.X));
        var top = (int)Math.Floor(Math.Min(a.Y, b.Y));
        var right = (int)Math.Ceiling(Math.Max(a.X, b.X));
        var bottom = (int)Math.Ceiling(Math.Max(a.Y, b.Y));
        return new Int32Rect(left, top, right - left, bottom - top);
    }

    private static bool IsTool(EditorCommand command, EditorTool tool) => command switch
    {
        EditorCommand.Crop => tool == EditorTool.Crop,
        EditorCommand.Text => tool == EditorTool.Text,
        EditorCommand.Rectangle => tool == EditorTool.Rectangle,
        EditorCommand.Arrow => tool == EditorTool.Arrow,
        EditorCommand.Ellipse => tool == EditorTool.Ellipse,
        EditorCommand.Pen => tool == EditorTool.Pen,
        EditorCommand.Highlight => tool == EditorTool.Highlight,
        EditorCommand.Blur => tool == EditorTool.Blur,
        _ => false,
    };

    private static string ToolGlyphFor(EditorTool tool) => tool switch
    {
        EditorTool.Crop => "",
        EditorTool.Text => "",
        EditorTool.Rectangle => "",
        EditorTool.Arrow => "",
        EditorTool.Ellipse => "",
        EditorTool.Pen => "",
        EditorTool.Highlight => "",
        EditorTool.Blur => "",
        _ => "",
    };

    private async Task ExecuteAsync(EditorCommand command, bool fromDone)
    {
        CommitText();
        switch (command)
        {
            case EditorCommand.Crop: _viewModel.Tool = EditorTool.Crop; break;
            case EditorCommand.Text: _viewModel.Tool = EditorTool.Text; break;
            case EditorCommand.Rectangle: _viewModel.Tool = EditorTool.Rectangle; break;
            case EditorCommand.Arrow: _viewModel.Tool = EditorTool.Arrow; break;
            case EditorCommand.Ellipse: _viewModel.Tool = EditorTool.Ellipse; break;
            case EditorCommand.Pen: _viewModel.Tool = EditorTool.Pen; break;
            case EditorCommand.Highlight: _viewModel.Tool = EditorTool.Highlight; break;
            case EditorCommand.Blur: _viewModel.Tool = EditorTool.Blur; break;
            case EditorCommand.Rotate: _viewModel.Rotate(); break;
            case EditorCommand.Undo: _viewModel.Undo(); break;
            case EditorCommand.Redo: _viewModel.Redo(); break;
            case EditorCommand.Copy: await _viewModel.CopyAsync(close: fromDone).ConfigureAwait(true); break;
            case EditorCommand.Save: _viewModel.Save(close: fromDone); break;
            case EditorCommand.SaveAs: _viewModel.SaveAs(this, close: fromDone); break;
            case EditorCommand.OpenFolder: _viewModel.OpenFolder(); break;
        }
    }

    private void OnBarButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse<EditorCommand>(tag, out var command))
        {
            _ = ExecuteAsync(command, fromDone: command is EditorCommand.Copy or EditorCommand.Save);
        }
    }

    private void OnToolsButtonClick(object sender, RoutedEventArgs e) =>
        OpenRing(ToolsButton.TranslatePoint(new Point(ToolsButton.ActualWidth / 2, 0), this));

    private void OpenRing(Point at)
    {
        CommitText();
        CancelDrag();
        var size = ToolRing.SizeDips;
        Canvas.SetLeft(Ring, Math.Clamp(at.X - (size / 2), 0, Math.Max(0, ActualWidth - size)));
        Canvas.SetTop(Ring, Math.Clamp(at.Y - (size / 2), 0, Math.Max(0, RingLayer.ActualHeight - size)));
        RingLayer.Visibility = Visibility.Visible;
        Ring.Open(_palette, command => IsTool(command, _viewModel.Tool));
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(EditorViewModel.State):
                Document.State = _viewModel.State;
                Preview.Clear();
                UpdateZoom();
                break;
            case nameof(EditorViewModel.Tool):
                ApplyTool();
                break;
            case nameof(EditorViewModel.Color):
                ApplyTool();
                UpdateSwatches();
                break;
        }
    }

    private void ApplyTool()
    {
        var tool = _viewModel.Tool;
        ToolGlyph.Text = ToolGlyphFor(tool);
        Surface.Cursor = tool switch
        {
            EditorTool.Text => Cursors.IBeam,
            EditorTool.Pen or EditorTool.Highlight => Cursors.Pen,
            _ => Cursors.Cross,
        };

        var inking = tool is EditorTool.Pen or EditorTool.Highlight;
        Ink.EditingMode = inking ? InkCanvasEditingMode.Ink : InkCanvasEditingMode.None;
        Ink.IsHitTestVisible = inking;
        Ink.DefaultDrawingAttributes = tool == EditorTool.Highlight
            ? new DrawingAttributes
            {
                Color = EditorViewModel.HighlighterColor,
                IsHighlighter = true,
                StylusTip = StylusTip.Rectangle,
                Width = _viewModel.HighlighterSize * 0.4,
                Height = _viewModel.HighlighterSize,
                FitToCurve = true,
            }
            : new DrawingAttributes
            {
                Color = _viewModel.Color,
                Width = _viewModel.StrokeThickness,
                Height = _viewModel.StrokeThickness,
                FitToCurve = true,
            };
    }

    private void BuildSwatches()
    {
        foreach (var color in EditorViewModel.Swatches)
        {
            var fill = new SolidColorBrush(color);
            fill.Freeze();
            var button = new Button
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(2, 0, 2, 0),
                Focusable = false,
                Cursor = Cursors.Hand,
                Tag = color,
                ToolTip = "Color for shapes, pen and text",
                Template = SwatchTemplate(),
                Content = new Ellipse { Width = 16, Height = 16, Fill = fill, Stroke = _palette.Border, StrokeThickness = 1 },
            };
            button.Click += (_, _) => _viewModel.Color = color;
            SwatchPanel.Children.Add(button);
        }

        UpdateSwatches();
    }

    private void UpdateSwatches()
    {
        foreach (var child in SwatchPanel.Children.OfType<Button>())
        {
            child.BorderBrush = child.Tag is Color c && c == _viewModel.Color ? _palette.Accent : Brushes.Transparent;
        }
    }

    private static ControlTemplate SwatchTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Button.BorderBrush)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    /// <summary>Fits the screenshot in the viewport, never above 100 % (one screenshot pixel per screen pixel).</summary>
    private void UpdateZoom()
    {
        var state = _viewModel.State;
        var dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var available = Viewport.ActualWidth > 0 ? new Size(Viewport.ActualWidth - 16, Viewport.ActualHeight - 16) : new Size(state.Width, state.Height);
        var factor = Math.Min(1 / dpiScale, Math.Min(available.Width / state.Width, available.Height / state.Height));
        factor = Math.Max(factor, 0.02);
        SurfaceScale.ScaleX = SurfaceScale.ScaleY = factor;

        // At 100 % the screenshot is copied pixel for pixel; zoomed out it is filtered so text stays legible.
        var zoom = factor * dpiScale;
        RenderOptions.SetBitmapScalingMode(Document, zoom >= 0.999 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        Title = zoom >= 0.999
            ? $"HaloDesk screenshot  ·  {state.Width} × {state.Height}"
            : $"HaloDesk screenshot  ·  {state.Width} × {state.Height}  ·  {zoom:P0}";
    }

    private void OnDpiChanged(object sender, DpiChangedEventArgs e)
    {
        // During the first placement WPF may resize the window for the target monitor's DPI; keep the planned bounds.
        if (_placement is { } placement)
        {
            _windows.SetBounds(new WindowInteropHelper(this).Handle, placement, topmost: false);
        }

        UpdateZoom();
    }

    private Point ImagePoint(MouseEventArgs e)
    {
        var p = e.GetPosition(Surface);
        var state = _viewModel.State;
        return new Point(Math.Clamp(p.X, 0, state.Width), Math.Clamp(p.Y, 0, state.Height));
    }

    /// <summary>Size of one screen pixel in screenshot pixels at the current zoom.</summary>
    private double ScreenPixel => 1 / (SurfaceScale.ScaleX * VisualTreeHelper.GetDpi(this).DpiScaleX);

    private void OnSurfaceMouseDown(object sender, MouseButtonEventArgs e)
    {
        var p = ImagePoint(e);
        switch (_viewModel.Tool)
        {
            case EditorTool.Pen or EditorTool.Highlight:
                return; // The InkCanvas handles these.
            case EditorTool.Text:
                if (_textBox is not null)
                {
                    CommitText();
                }
                else
                {
                    StartText(p);
                }

                e.Handled = true;
                return;
        }

        _dragStart = p;
        Surface.CaptureMouse();
        e.Handled = true;
    }

    private void OnSurfaceMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start)
        {
            return;
        }

        var p = ImagePoint(e);
        switch (_viewModel.Tool)
        {
            case EditorTool.Rectangle or EditorTool.Ellipse or EditorTool.Arrow:
                Preview.ShowShape(CreateShape(start, p));
                break;
            case EditorTool.Crop or EditorTool.Blur:
                var r = ToPixelRect(start, p);
                Preview.ShowRegion(new Rect(r.X, r.Y, r.Width, r.Height), _viewModel.Tool == EditorTool.Crop, _palette.Accent, ScreenPixel);
                break;
        }
    }

    private void OnSurfaceMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragStart is not { } start)
        {
            return;
        }

        var end = ImagePoint(e);
        CancelDrag();
        var tiny = (end - start).Length < 3 * ScreenPixel;
        switch (_viewModel.Tool)
        {
            case EditorTool.Rectangle or EditorTool.Ellipse or EditorTool.Arrow when !tiny:
                _viewModel.Add(CreateShape(start, end));
                break;
            case EditorTool.Crop when !tiny:
                _viewModel.Crop(ToPixelRect(start, end));
                break;
            case EditorTool.Blur when !tiny:
                if (_viewModel.CreatePixelate(ToPixelRect(start, end)) is { } blur)
                {
                    _viewModel.Add(blur);
                }

                break;
        }

        e.Handled = true;
    }

    private void CancelDrag()
    {
        _dragStart = null;
        if (Surface.IsMouseCaptured)
        {
            Surface.ReleaseMouseCapture();
        }

        Preview.Clear();
    }

    private ShapeAnnotation CreateShape(Point start, Point end)
    {
        var kind = _viewModel.Tool switch
        {
            EditorTool.Ellipse => ShapeKind.Ellipse,
            EditorTool.Arrow => ShapeKind.Arrow,
            _ => ShapeKind.Rectangle,
        };
        var thickness = kind == ShapeKind.Arrow ? _viewModel.ArrowThickness : _viewModel.StrokeThickness;
        return new ShapeAnnotation(kind, start, end, _viewModel.Color, thickness);
    }

    private void OnStrokeCollected(object? sender, InkCanvasStrokeCollectedEventArgs e)
    {
        // The InkCanvas only holds the stroke being drawn; finished strokes become annotations (undoable, rendered by the document).
        Ink.Strokes.Remove(e.Stroke);
        _viewModel.Add(new InkAnnotation(e.Stroke.Clone(), e.Stroke.DrawingAttributes.IsHighlighter));
    }

    private void StartText(Point at)
    {
        var brush = new SolidColorBrush(_viewModel.Color);
        brush.Freeze();
        _textOrigin = at;
        _textBox = new TextBox
        {
            FontFamily = TextAnnotation.Font,
            FontWeight = TextAnnotation.Weight,
            FontSize = _viewModel.FontSize,
            Foreground = brush,
            CaretBrush = brush,
            Background = Brushes.Transparent,
            BorderBrush = _palette.Accent,
            BorderThickness = new Thickness(ScreenPixel),
            Padding = new Thickness(0),
            AcceptsReturn = true,
            MinWidth = _viewModel.FontSize * 2,
        };
        _textBox.PreviewKeyDown += OnTextBoxKeyDown;
        Canvas.SetLeft(_textBox, at.X);
        Canvas.SetTop(_textBox, at.Y);
        TextLayer.Children.Add(_textBox);
        _textBox.Focus();
    }

    private void OnTextBoxKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift):
                CommitText();
                e.Handled = true;
                break;
            case Key.Escape:
                RemoveTextBox();
                e.Handled = true;
                break;
        }
    }

    private void CommitText()
    {
        if (_textBox is null)
        {
            return;
        }

        var text = _textBox.Text.TrimEnd();
        if (text.Length > 0)
        {
            // Match where the text box draws its text: inside its border and the text view's 2 px side margin.
            var inset = new Vector(_textBox.BorderThickness.Left + 2, _textBox.BorderThickness.Top);
            _viewModel.Add(new TextAnnotation(_textOrigin + inset, text, _viewModel.Color, _viewModel.FontSize));
        }

        RemoveTextBox();
    }

    private void RemoveTextBox()
    {
        if (_textBox is null)
        {
            return;
        }

        _textBox.PreviewKeyDown -= OnTextBoxKeyDown;
        TextLayer.Children.Remove(_textBox);
        _textBox = null;
        Focus();
    }
}
