using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Imaging;

/// <summary>A 32-bit BGRA image in memory (4 bytes per pixel, top-down rows).</summary>
public sealed class PixelBuffer
{
    /// <summary>Bytes per pixel.</summary>
    public const int BytesPerPixel = 4;

    /// <summary>Initializes a new instance of the <see cref="PixelBuffer"/> class.</summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="stride">Bytes per row (at least <c>width * 4</c>).</param>
    /// <param name="pixels">Pixel data, <c>stride * height</c> bytes or more.</param>
    public PixelBuffer(int width, int height, int stride, byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, width * BytesPerPixel);
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, stride * height);
        Width = width;
        Height = height;
        Stride = stride;
        Pixels = pixels;
    }

    /// <summary>Gets the width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the number of bytes per row.</summary>
    public int Stride { get; }

    /// <summary>Gets the pixel bytes in B, G, R, A order.</summary>
#pragma warning disable CA1819 // A raw buffer is the point of this type; copying it on every access would defeat it.
    public byte[] Pixels { get; }
#pragma warning restore CA1819

    /// <summary>Gets the bounds of the whole image (origin 0,0).</summary>
    public Rect Bounds => new(0, 0, Width, Height);

    /// <summary>Creates a blank (transparent black) image.</summary>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    /// <returns>The image.</returns>
    public static PixelBuffer Create(int width, int height) => new(width, height, width * BytesPerPixel, new byte[width * BytesPerPixel * height]);

    /// <summary>Copies part of the image.</summary>
    /// <param name="region">Region in this image's pixel coordinates; it is clipped to the image.</param>
    /// <returns>The copy, or <see langword="null"/> if the region does not overlap the image.</returns>
    public PixelBuffer? Crop(Rect region)
    {
        var r = region.Intersect(Bounds);
        if (r.IsEmpty)
        {
            return null;
        }

        var result = Create(r.Width, r.Height);
        var rowBytes = r.Width * BytesPerPixel;
        for (var y = 0; y < r.Height; y++)
        {
            Buffer.BlockCopy(Pixels, ((r.Top + y) * Stride) + (r.Left * BytesPerPixel), result.Pixels, y * result.Stride, rowBytes);
        }

        return result;
    }

    /// <summary>Gets the pixel at (<paramref name="x"/>, <paramref name="y"/>) as 0xAARRGGBB.</summary>
    /// <param name="x">Column.</param>
    /// <param name="y">Row.</param>
    /// <returns>The packed color.</returns>
    public uint GetPixel(int x, int y)
    {
        var i = (y * Stride) + (x * BytesPerPixel);
        return (uint)(Pixels[i] | (Pixels[i + 1] << 8) | (Pixels[i + 2] << 16) | (Pixels[i + 3] << 24));
    }

    /// <summary>Sets the pixel at (<paramref name="x"/>, <paramref name="y"/>) from 0xAARRGGBB.</summary>
    /// <param name="x">Column.</param>
    /// <param name="y">Row.</param>
    /// <param name="argb">The packed color.</param>
    public void SetPixel(int x, int y, uint argb)
    {
        var i = (y * Stride) + (x * BytesPerPixel);
        Pixels[i] = (byte)argb;
        Pixels[i + 1] = (byte)(argb >> 8);
        Pixels[i + 2] = (byte)(argb >> 16);
        Pixels[i + 3] = (byte)(argb >> 24);
    }
}
