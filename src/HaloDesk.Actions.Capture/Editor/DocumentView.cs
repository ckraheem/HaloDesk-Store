using System.Windows;
using System.Windows.Media;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>Draws the current <see cref="EditorState"/> with the same code that renders the saved image.</summary>
internal sealed class DocumentView : FrameworkElement
{
    private EditorState? _state;

    /// <summary>Gets or sets the state to draw.</summary>
    public EditorState? State
    {
        get => _state;
        set
        {
            _state = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => _state is null ? default : new Size(_state.Width, _state.Height);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        _state?.Draw(drawingContext);
    }
}

/// <summary>Draws the shape being dragged, or the crop / blur rectangle being chosen.</summary>
internal sealed class PreviewLayer : FrameworkElement
{
    private static readonly Brush CropDim = Frozen(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)));
    private static readonly Brush BlurFill = Frozen(new SolidColorBrush(Color.FromArgb(0x55, 0x80, 0x80, 0x80)));

    private Annotation? _shape;
    private Rect? _region;
    private bool _isCrop;
    private Brush _accent = Brushes.DodgerBlue;
    private double _pixel = 1;

    /// <summary>Shows a shape preview.</summary>
    /// <param name="shape">The shape.</param>
    public void ShowShape(Annotation shape)
    {
        _shape = shape;
        _region = null;
        InvalidateVisual();
    }

    /// <summary>Shows a crop or blur rectangle.</summary>
    /// <param name="region">Region in image pixels.</param>
    /// <param name="isCrop">Crop dims everything outside; blur shades the area.</param>
    /// <param name="accent">Border color.</param>
    /// <param name="pixel">Size of one screen pixel in image pixels (keeps the border one pixel wide at any zoom).</param>
    public void ShowRegion(Rect region, bool isCrop, Brush accent, double pixel)
    {
        _shape = null;
        _region = region;
        _isCrop = isCrop;
        _accent = accent;
        _pixel = pixel;
        InvalidateVisual();
    }

    /// <summary>Clears the preview.</summary>
    public void Clear()
    {
        _shape = null;
        _region = null;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        _shape?.Draw(drawingContext);
        if (_region is not { } region)
        {
            return;
        }

        var pen = new Pen(_accent, _pixel * 1.5) { DashStyle = DashStyles.Dash };
        if (_isCrop)
        {
            var whole = new RectangleGeometry(new Rect(RenderSize));
            drawingContext.DrawGeometry(CropDim, null, new CombinedGeometry(GeometryCombineMode.Exclude, whole, new RectangleGeometry(region)));
            drawingContext.DrawRectangle(null, pen, region);
        }
        else
        {
            drawingContext.DrawRectangle(BlurFill, pen, region);
        }
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
