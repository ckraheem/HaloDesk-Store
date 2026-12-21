using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HaloDesk.Core.Imaging;

namespace HaloDesk.Actions.Capture.Imaging;

/// <summary>Converts between <see cref="PixelBuffer"/> and WPF bitmaps, and encodes screenshots.</summary>
internal static class BitmapConversions
{
    /// <summary>Wraps pixels in a frozen 96-DPI bitmap, so one bitmap pixel is one unit in a drawing.</summary>
    /// <param name="pixels">BGRA pixels.</param>
    /// <returns>The bitmap.</returns>
    public static BitmapSource ToBitmapSource(PixelBuffer pixels)
    {
        var bitmap = BitmapSource.Create(pixels.Width, pixels.Height, 96, 96, PixelFormats.Bgra32, null, pixels.Pixels, pixels.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Copies a bitmap's pixels as BGRA.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <returns>The pixels.</returns>
    public static PixelBuffer ToPixelBuffer(BitmapSource bitmap)
    {
        BitmapSource source = bitmap.Format == PixelFormats.Bgra32 || bitmap.Format == PixelFormats.Pbgra32
            ? bitmap
            : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var buffer = PixelBuffer.Create(source.PixelWidth, source.PixelHeight);
        source.CopyPixels(buffer.Pixels, buffer.Stride, 0);
        return buffer;
    }

    /// <summary>Crops a bitmap to <paramref name="region"/> (clipped to the bitmap).</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="region">Region in pixels.</param>
    /// <returns>The frozen crop, or <see langword="null"/> if the region is outside the bitmap.</returns>
    public static BitmapSource? Crop(BitmapSource bitmap, Int32Rect region)
    {
        var left = Math.Max(0, region.X);
        var top = Math.Max(0, region.Y);
        var right = Math.Min(bitmap.PixelWidth, region.X + region.Width);
        var bottom = Math.Min(bitmap.PixelHeight, region.Y + region.Height);
        if (right <= left || bottom <= top)
        {
            return null;
        }

        // Copy into a fresh bitmap so the cropped state does not keep the full-size source alive.
        var cropped = new CroppedBitmap(bitmap, new Int32Rect(left, top, right - left, bottom - top));
        return ToBitmapSource(ToPixelBuffer(cropped));
    }

    /// <summary>Rotates a bitmap by 90° clockwise.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <returns>The frozen rotated bitmap.</returns>
    public static BitmapSource RotateClockwise(BitmapSource bitmap) =>
        ToBitmapSource(ToPixelBuffer(new TransformedBitmap(bitmap, new RotateTransform(90))));

    /// <summary>Encodes a bitmap as PNG.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="stream">Destination.</param>
    public static void WritePng(BitmapSource bitmap, Stream stream)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);
    }

    /// <summary>Encodes a bitmap as JPEG.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="stream">Destination.</param>
    /// <param name="quality">Quality 1–100.</param>
    public static void WriteJpeg(BitmapSource bitmap, Stream stream, int quality)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = Math.Clamp(quality, 1, 100) };
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0)));
        encoder.Save(stream);
    }
}
