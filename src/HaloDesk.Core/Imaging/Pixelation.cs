using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Imaging;

/// <summary>Pixelates part of an image (the "blur" tool), replacing each block with its average color.</summary>
public static class Pixelation
{
    /// <summary>Block size at 100 % scaling. Large enough that text in the block cannot be read.</summary>
    public const int BaseBlockSize = 12;

    /// <summary>Gets the block size for an image captured at <paramref name="scale"/> (1.0 = 96 DPI).</summary>
    /// <param name="scale">Display scale of the captured screen.</param>
    /// <returns>Block size in pixels, at least 4.</returns>
    public static int BlockSizeFor(double scale) => Math.Max(4, (int)Math.Round(BaseBlockSize * (scale > 0 ? scale : 1)));

    /// <summary>
    /// Returns a pixelated copy of <paramref name="region"/>. Blocks are aligned to the region's top-left corner; edge blocks
    /// may be smaller. The source is not modified.
    /// </summary>
    /// <param name="source">The image.</param>
    /// <param name="region">Region in the image's pixel coordinates; it is clipped to the image.</param>
    /// <param name="blockSize">Block edge in pixels (1 returns an unchanged copy).</param>
    /// <returns>The pixelated patch (the size of the clipped region), or <see langword="null"/> if the region is outside the image.</returns>
    public static PixelBuffer? Pixelate(PixelBuffer source, Rect region, int blockSize)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockSize);

        var patch = source.Crop(region);
        if (patch is null || blockSize == 1)
        {
            return patch;
        }

        var px = patch.Pixels;
        for (var by = 0; by < patch.Height; by += blockSize)
        {
            var bh = Math.Min(blockSize, patch.Height - by);
            for (var bx = 0; bx < patch.Width; bx += blockSize)
            {
                var bw = Math.Min(blockSize, patch.Width - bx);
                long b = 0, g = 0, r = 0, a = 0;
                for (var y = by; y < by + bh; y++)
                {
                    var i = (y * patch.Stride) + (bx * PixelBuffer.BytesPerPixel);
                    for (var x = 0; x < bw; x++, i += PixelBuffer.BytesPerPixel)
                    {
                        b += px[i];
                        g += px[i + 1];
                        r += px[i + 2];
                        a += px[i + 3];
                    }
                }

                var count = bw * bh;
                var half = count / 2; // Round to nearest.
                var avgB = (byte)((b + half) / count);
                var avgG = (byte)((g + half) / count);
                var avgR = (byte)((r + half) / count);
                var avgA = (byte)((a + half) / count);
                for (var y = by; y < by + bh; y++)
                {
                    var i = (y * patch.Stride) + (bx * PixelBuffer.BytesPerPixel);
                    for (var x = 0; x < bw; x++, i += PixelBuffer.BytesPerPixel)
                    {
                        px[i] = avgB;
                        px[i + 1] = avgG;
                        px[i + 2] = avgR;
                        px[i + 3] = avgA;
                    }
                }
            }
        }

        return patch;
    }
}
