using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HaloDesk.Actions.Capture.Editor;
using HaloDesk.Actions.Capture.Imaging;
using HaloDesk.Core.Imaging;

namespace HaloDesk.Actions.Tests.Capture;

public class EditorTests
{
    private static readonly Color Red = Color.FromRgb(0xE8, 0x11, 0x23);

    [Fact]
    public void Render_keeps_native_resolution_and_copies_untouched_pixels_exactly() => Sta.Run(() =>
    {
        // A 150 % screenshot: annotations are in screenshot pixels, never DIPs.
        var source = Gradient(300, 200);
        var state = new EditorState(BitmapConversions.ToBitmapSource(source), [new ShapeAnnotation(ShapeKind.Rectangle, new Point(50, 50), new Point(150, 120), Red, 4)]);

        var rendered = BitmapConversions.ToPixelBuffer(state.Render());

        rendered.Width.Should().Be(300);
        rendered.Height.Should().Be(200);
        rendered.GetPixel(10, 10).Should().Be(source.GetPixel(10, 10));
        rendered.GetPixel(299, 199).Should().Be(source.GetPixel(299, 199));
        rendered.GetPixel(100, 100).Should().Be(source.GetPixel(100, 100)); // inside the outline
        rendered.GetPixel(100, 50).Should().Be(Argb(Red)); // on the top edge, at its native position
        rendered.GetPixel(50, 85).Should().Be(Argb(Red)); // on the left edge
    });

    [Fact]
    public void Arrow_head_points_at_the_end()
    {
        var arrow = new ShapeAnnotation(ShapeKind.Arrow, new Point(0, 0), new Point(100, 0), Red, 4);

        var head = arrow.ArrowHead()!.Value;

        head.Tip.Should().Be(new Point(100, 0));
        head.Left.X.Should().BeApproximately(84, 0.001); // head length max(4 * 4, 10) = 16
        head.Right.X.Should().BeApproximately(84, 0.001);
        (head.Left.Y - head.Right.Y).Should().BeApproximately(16, 0.001);
        new ShapeAnnotation(ShapeKind.Arrow, new Point(5, 5), new Point(5, 5), Red, 4).ArrowHead().Should().BeNull();
    }

    [Fact]
    public void Blur_pixelates_the_screenshot_area_in_the_saved_image() => Sta.Run(() =>
    {
        var source = Gradient(120, 80);
        var vm = new EditorViewModel(BitmapConversions.ToBitmapSource(source), 1.0, DateTime.Now, services: null);

        var blur = vm.CreatePixelate(new Int32Rect(110, 70, 40, 40))!; // runs off the image: clipped
        vm.Add(blur);
        var rendered = BitmapConversions.ToPixelBuffer(vm.State.Render());

        blur.Region.Should().Be(new Int32Rect(110, 70, 10, 10));
        var expected = Pixelation.Pixelate(source, new Core.Geometry.Rect(110, 70, 10, 10), Pixelation.BlockSizeFor(1.0))!;
        rendered.GetPixel(115, 75).Should().Be(expected.GetPixel(5, 5));
        rendered.GetPixel(110, 70).Should().Be(rendered.GetPixel(119, 79)); // one 12 px block covers the clipped 10 px area
        rendered.GetPixel(109, 69).Should().Be(source.GetPixel(109, 69));
    });

    [Fact]
    public void Crop_merges_annotations_and_undo_restores_them() => Sta.Run(() =>
    {
        var source = Gradient(300, 200);
        var vm = new EditorViewModel(BitmapConversions.ToBitmapSource(source), 1.0, DateTime.Now, services: null);
        vm.Add(new ShapeAnnotation(ShapeKind.Rectangle, new Point(50, 50), new Point(150, 120), Red, 4));

        vm.Crop(new Int32Rect(40, 40, 120, 90)).Should().BeTrue();

        vm.State.Width.Should().Be(120);
        vm.State.Height.Should().Be(90);
        vm.State.Annotations.Should().BeEmpty();
        var cropped = BitmapConversions.ToPixelBuffer(vm.State.Image);
        cropped.GetPixel(60, 10).Should().Be(Argb(Red)); // (100, 50) before the crop
        cropped.GetPixel(0, 0).Should().Be(source.GetPixel(40, 40));

        vm.Undo().Should().BeTrue();
        vm.State.Width.Should().Be(300);
        vm.State.Annotations.Should().ContainSingle();
        vm.Redo().Should().BeTrue();
        vm.State.Width.Should().Be(120);
    });

    [Fact]
    public void Tiny_or_full_size_crops_are_ignored() => Sta.Run(() =>
    {
        var vm = new EditorViewModel(BitmapConversions.ToBitmapSource(Gradient(50, 50)), 1.0, DateTime.Now, services: null);

        vm.Crop(new Int32Rect(10, 10, 1, 30)).Should().BeFalse();
        vm.Crop(new Int32Rect(-10, -10, 100, 100)).Should().BeFalse();
        vm.CanUndo.Should().BeFalse();
    });

    [Fact]
    public void Rotate_turns_the_image_clockwise() => Sta.Run(() =>
    {
        var source = Gradient(300, 200);
        var vm = new EditorViewModel(BitmapConversions.ToBitmapSource(source), 1.0, DateTime.Now, services: null);

        vm.Rotate();

        vm.State.Width.Should().Be(200);
        vm.State.Height.Should().Be(300);
        var rotated = BitmapConversions.ToPixelBuffer(vm.State.Image);
        rotated.GetPixel(0, 0).Should().Be(source.GetPixel(0, 199)); // bottom-left moves to top-left
        rotated.GetPixel(199, 0).Should().Be(source.GetPixel(0, 0));
    });

    [Fact]
    public void Unsaved_changes_are_tracked_from_the_first_edit() => Sta.Run(() =>
    {
        var vm = new EditorViewModel(BitmapConversions.ToBitmapSource(Gradient(20, 20)), 2.0, DateTime.Now, services: null);

        vm.HasUnsavedChanges.Should().BeFalse();
        vm.Add(new TextAnnotation(new Point(1, 1), "hi", Red, vm.FontSize));
        vm.HasUnsavedChanges.Should().BeTrue();
        vm.Undo();
        vm.HasUnsavedChanges.Should().BeFalse();

        // Defaults scale with the captured monitor (200 % here).
        vm.StrokeThickness.Should().Be(6);
        vm.FontSize.Should().Be(40);
    });

    [Fact]
    public void Text_and_ink_render_inside_the_image() => Sta.Run(() =>
    {
        var source = Solid(200, 100, 0xFFFFFFFF);
        var stroke = new System.Windows.Ink.Stroke(new System.Windows.Input.StylusPointCollection(new[] { new System.Windows.Input.StylusPoint(20, 80), new System.Windows.Input.StylusPoint(180, 80) }))
        {
            DrawingAttributes = new System.Windows.Ink.DrawingAttributes { Color = Colors.Blue, Width = 6, Height = 6 },
        };
        var state = new EditorState(BitmapConversions.ToBitmapSource(source), [new TextAnnotation(new Point(10, 10), "Hello", Colors.Black, 30), new InkAnnotation(stroke, IsHighlighter: false)]);

        var rendered = BitmapConversions.ToPixelBuffer(state.Render());

        Enumerable.Range(10, 80).Any(x => Enumerable.Range(10, 40).Any(y => rendered.GetPixel(x, y) != 0xFFFFFFFF)).Should().BeTrue();
        rendered.GetPixel(100, 80).Should().Be(0xFF0000FF);
        rendered.GetPixel(100, 95).Should().Be(0xFFFFFFFF);
    });

    [Fact]
    public void Png_round_trip_is_lossless() => Sta.Run(() =>
    {
        var source = Gradient(64, 48);
        using var stream = new MemoryStream();

        BitmapConversions.WritePng(BitmapConversions.ToBitmapSource(source), stream);
        stream.Position = 0;
        var decoded = BitmapConversions.ToPixelBuffer(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));

        decoded.Width.Should().Be(64);
        decoded.Pixels.Should().Equal(source.Pixels);
    });

    private static uint Argb(Color c) => 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;

    private static PixelBuffer Solid(int width, int height, uint argb)
    {
        var image = PixelBuffer.Create(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image.SetPixel(x, y, argb);
            }
        }

        return image;
    }

    private static PixelBuffer Gradient(int width, int height)
    {
        var image = PixelBuffer.Create(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image.SetPixel(x, y, 0xFF000000u | ((uint)(x % 256) << 16) | ((uint)(y % 256) << 8) | (uint)((x + y) % 256));
            }
        }

        return image;
    }
}
