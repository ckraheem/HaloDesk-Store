using System.Collections.Immutable;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>
/// One undo step of the editor: the screenshot and the annotations on it. Crop and rotate first flatten the annotations into the
/// screenshot, so every state is a bitmap plus a list of annotations in that bitmap's pixel coordinates.
/// </summary>
/// <param name="Image">The screenshot (frozen, 96 DPI).</param>
/// <param name="Annotations">Annotations, drawn in order.</param>
internal sealed record EditorState(BitmapSource Image, ImmutableList<Annotation> Annotations)
{
    /// <summary>Gets the width in pixels.</summary>
    public int Width => Image.PixelWidth;

    /// <summary>Gets the height in pixels.</summary>
    public int Height => Image.PixelHeight;

    /// <summary>Draws the screenshot and its annotations in image-pixel coordinates.</summary>
    /// <param name="dc">Drawing context.</param>
    public void Draw(DrawingContext dc)
    {
        dc.DrawImage(Image, new Rect(0, 0, Width, Height));
        foreach (var annotation in Annotations)
        {
            annotation.Draw(dc);
        }
    }

    /// <summary>Renders the screenshot with its annotations at native resolution (one output pixel per screenshot pixel).</summary>
    /// <returns>A frozen bitmap.</returns>
    public BitmapSource Render()
    {
        var visual = new DrawingVisual();

        // The screenshot is copied pixel for pixel; annotations stay anti-aliased.
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var dc = visual.RenderOpen())
        {
            Draw(dc);
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Gets a state with the annotations merged into the image.</summary>
    /// <returns>The flattened state (this one if there is nothing to merge).</returns>
    public EditorState Flatten() => Annotations.IsEmpty ? this : new EditorState(Render(), []);
}
