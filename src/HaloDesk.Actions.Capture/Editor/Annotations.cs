using System.Globalization;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>
/// Something drawn on top of the screenshot. Coordinates are image pixels, so drawing at 96 DPI reproduces the annotation at the
/// screenshot's native resolution. Annotations are immutable once added.
/// </summary>
internal abstract record Annotation
{
    /// <summary>Draws the annotation.</summary>
    /// <param name="dc">Drawing context in image-pixel coordinates.</param>
    public abstract void Draw(DrawingContext dc);

    /// <summary>Creates a frozen round-capped pen.</summary>
    /// <param name="color">Color.</param>
    /// <param name="thickness">Thickness in pixels.</param>
    /// <returns>The pen.</returns>
    protected static Pen CreatePen(Color color, double thickness)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}

/// <summary>Shape kinds.</summary>
internal enum ShapeKind
{
    /// <summary>Rectangle outline.</summary>
    Rectangle,

    /// <summary>Ellipse outline.</summary>
    Ellipse,

    /// <summary>Arrow pointing at <see cref="ShapeAnnotation.End"/>.</summary>
    Arrow,
}

/// <summary>A rectangle, ellipse or arrow dragged from <paramref name="Start"/> to <paramref name="End"/>.</summary>
/// <param name="Kind">Shape.</param>
/// <param name="Start">Drag start.</param>
/// <param name="End">Drag end (the arrow tip).</param>
/// <param name="Color">Stroke color.</param>
/// <param name="Thickness">Stroke thickness in pixels.</param>
internal sealed record ShapeAnnotation(ShapeKind Kind, Point Start, Point End, Color Color, double Thickness) : Annotation
{
    /// <inheritdoc />
    public override void Draw(DrawingContext dc)
    {
        var pen = CreatePen(Color, Thickness);
        switch (Kind)
        {
            case ShapeKind.Rectangle:
                dc.DrawRectangle(null, pen, new Rect(Start, End));
                break;
            case ShapeKind.Ellipse:
                var box = new Rect(Start, End);
                dc.DrawEllipse(null, pen, new Point(box.X + (box.Width / 2), box.Y + (box.Height / 2)), box.Width / 2, box.Height / 2);
                break;
            case ShapeKind.Arrow:
                DrawArrow(dc, pen);
                break;
        }
    }

    /// <summary>Gets the arrow head triangle (tip first), or <see langword="null"/> if the arrow is too short to draw.</summary>
    /// <returns>Tip, left corner, right corner.</returns>
    public (Point Tip, Point Left, Point Right)? ArrowHead()
    {
        var direction = End - Start;
        var length = direction.Length;
        if (length < 1)
        {
            return null;
        }

        direction /= length;
        var headLength = Math.Min(length, Math.Max(Thickness * 4, 10));
        var basePoint = End - (direction * headLength);
        var normal = new Vector(-direction.Y, direction.X) * (headLength * 0.5);
        return (End, basePoint + normal, basePoint - normal);
    }

    private void DrawArrow(DrawingContext dc, Pen pen)
    {
        if (ArrowHead() is not { } head)
        {
            return;
        }

        // The shaft stops inside the head so its round cap does not poke through the tip.
        var shaftEnd = head.Left + ((head.Right - head.Left) / 2);
        dc.DrawLine(pen, Start, shaftEnd);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(head.Tip, isFilled: true, isClosed: true);
            ctx.LineTo(head.Left, isStroked: true, isSmoothJoin: true);
            ctx.LineTo(head.Right, isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        dc.DrawGeometry(pen.Brush, CreatePen(Color, Math.Max(1, Thickness / 2)), geometry);
    }
}

/// <summary>A pen or highlighter stroke.</summary>
/// <param name="Stroke">The stroke (a private copy; never modified).</param>
/// <param name="IsHighlighter">Whether it is drawn as a translucent highlighter.</param>
internal sealed record InkAnnotation(Stroke Stroke, bool IsHighlighter) : Annotation
{
    /// <summary>Opacity of highlighter strokes.</summary>
    public const double HighlighterOpacity = 0.45;

    /// <inheritdoc />
    public override void Draw(DrawingContext dc)
    {
        var attributes = Stroke.DrawingAttributes.Clone();
        attributes.IsHighlighter = false;
        if (IsHighlighter)
        {
            dc.PushOpacity(HighlighterOpacity);
            Stroke.Draw(dc, attributes);
            dc.Pop();
        }
        else
        {
            Stroke.Draw(dc, attributes);
        }
    }
}

/// <summary>A text label whose top-left corner is <paramref name="Origin"/>.</summary>
/// <param name="Origin">Top-left corner.</param>
/// <param name="Text">Text (may contain line breaks).</param>
/// <param name="Color">Text color.</param>
/// <param name="FontSize">Font size in pixels.</param>
internal sealed record TextAnnotation(Point Origin, string Text, Color Color, double FontSize) : Annotation
{
    /// <summary>The font used for text annotations (and the text box that edits them).</summary>
    public static readonly FontFamily Font = new("Segoe UI");

    /// <summary>The weight used for text annotations.</summary>
    public static readonly FontWeight Weight = FontWeights.SemiBold;

    /// <inheritdoc />
    public override void Draw(DrawingContext dc)
    {
        var brush = new SolidColorBrush(Color);
        brush.Freeze();
        var text = new FormattedText(
            Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(Font, FontStyles.Normal, Weight, FontStretches.Normal),
            FontSize,
            brush,
            pixelsPerDip: 1.0);
        dc.DrawText(text, Origin);
    }
}

/// <summary>A pixelated area ("blur"). The patch is computed from the screenshot when the area is chosen.</summary>
/// <param name="Region">Area in image pixels.</param>
/// <param name="Patch">Pixelated pixels of exactly that area.</param>
internal sealed record PixelateAnnotation(Int32Rect Region, BitmapSource Patch) : Annotation
{
    /// <inheritdoc />
    public override void Draw(DrawingContext dc) => dc.DrawImage(Patch, new Rect(Region.X, Region.Y, Region.Width, Region.Height));
}
