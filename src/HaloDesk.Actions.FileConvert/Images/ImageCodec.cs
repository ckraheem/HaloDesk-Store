using ImageMagick;

namespace HaloDesk.Actions.FileConvert.Images;

/// <summary>Magick.NET helpers shared by the image actions. Every method reads the source and writes a different output path.</summary>
internal static class ImageCodec
{
    /// <summary>Output formats for <c>image.convert</c>, keyed by the <c>format</c> argument.</summary>
    public static readonly IReadOnlyDictionary<string, (MagickFormat Format, string Extension)> Targets =
        new Dictionary<string, (MagickFormat, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["png"] = (MagickFormat.Png, ".png"),
            ["jpg"] = (MagickFormat.Jpeg, ".jpg"),
            ["jpeg"] = (MagickFormat.Jpeg, ".jpg"),
            ["webp"] = (MagickFormat.WebP, ".webp"),
            ["avif"] = (MagickFormat.Avif, ".avif"),
            ["ico"] = (MagickFormat.Ico, ".ico"),
            ["bmp"] = (MagickFormat.Bmp, ".bmp"),
            ["tif"] = (MagickFormat.Tiff, ".tiff"),
            ["tiff"] = (MagickFormat.Tiff, ".tiff"),
            ["pdf"] = (MagickFormat.Pdf, ".pdf"),
            ["gif"] = (MagickFormat.Gif, ".gif"),
            ["jxl"] = (MagickFormat.Jxl, ".jxl"),
        };

    /// <summary>Icon sizes written to multi-size ICO files.</summary>
    private static readonly uint[] IconSizes = [16, 24, 32, 48, 64, 128, 256];

    /// <summary>Converts <paramref name="source"/> to <paramref name="format"/>.</summary>
    /// <param name="source">Source image.</param>
    /// <param name="output">Output path.</param>
    /// <param name="format">Target format.</param>
    /// <param name="quality">Quality (1–100) for JPG, WEBP, AVIF and JXL.</param>
    /// <param name="ct">Cancellation.</param>
    public static void Convert(string source, string output, MagickFormat format, uint quality, CancellationToken ct) =>
        Convert(source, output, format, new ImageOptions(quality), ct);

    /// <summary>Converts <paramref name="source"/> to <paramref name="format"/>, applying <paramref name="options"/> (a preset).</summary>
    /// <param name="source">Source image.</param>
    /// <param name="output">Output path.</param>
    /// <param name="format">Target format.</param>
    /// <param name="options">Quality, size limit, DPI, grayscale, metadata and background.</param>
    /// <param name="ct">Cancellation.</param>
    public static void Convert(string source, string output, MagickFormat format, ImageOptions options, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        using var frames = Read(source);
        ct.ThrowIfCancellationRequested();

        if (format == MagickFormat.Ico)
        {
            using var icon = Largest(frames).Clone();
            Apply(icon, format, options);
            WriteIcon(icon, output);
            return;
        }

        // Animated GIF/WEBP and multi-page TIFF/PDF keep every frame; other formats take the first (largest for icons).
        // A PSD's frames are its layers: only the flattened image (the first frame) is wanted.
        var keepFrames = frames.Count > 1 && !IsLayered(source) && format is MagickFormat.Gif or MagickFormat.WebP or MagickFormat.Tiff or MagickFormat.Pdf;
        if (keepFrames && (format is MagickFormat.WebP || options.Resizes))
        {
            frames.Coalesce(); // Animation frames can be partial; resizing or WEBP needs whole ones.
        }

        using var result = new MagickImageCollection();
        foreach (var frame in keepFrames ? frames : [IsLayered(source) ? frames[0] : Largest(frames)])
        {
            ct.ThrowIfCancellationRequested();
            var image = frame.Clone();
            Apply(image, format, options);
            result.Add(image);
        }

        result.Write(output, format);
    }

    /// <summary>Applies the options to one frame, in the order that keeps quality: orient, shrink, flatten, gray, metadata.</summary>
    private static void Apply(IMagickImage<byte> image, MagickFormat format, ImageOptions options)
    {
        image.AutoOrient();
        if (options.Resizes)
        {
            var scale = Math.Min(
                options.MaxWidth is { } w ? (double)w / image.Width : 1,
                options.MaxHeight is { } h ? (double)h / image.Height : 1);
            if (scale < 1)
            {
                image.Resize(new MagickGeometry(
                    Math.Max(1u, (uint)Math.Round(image.Width * scale)),
                    Math.Max(1u, (uint)Math.Round(image.Height * scale))) { IgnoreAspectRatio = true });
            }
        }

        // JPG has no transparency: flatten onto the background (white by default) instead of black.
        var background = options.Background ?? (format == MagickFormat.Jpeg ? MagickColors.White : null);
        if (background is not null && image.HasAlpha)
        {
            image.BackgroundColor = background;
            image.Alpha(AlphaAction.Remove);
        }

        // After flattening, so the background turns gray too.
        if (options.Grayscale)
        {
            image.Grayscale();
        }

        if (options.Dpi is { } dpi)
        {
            image.Density = new Density(dpi, dpi, DensityUnit.PixelsPerInch);
        }

        if (options.StripMetadata)
        {
            var profile = image.GetColorProfile();
            image.Strip();
            if (profile is not null)
            {
                image.SetProfile(profile); // Colors stay right; only camera data, location and comments go.
            }
        }

        if (format is MagickFormat.Jpeg or MagickFormat.WebP or MagickFormat.Avif or MagickFormat.Jxl)
        {
            image.Quality = options.Quality;
        }
    }

    private static bool IsLayered(string source) =>
        Path.GetExtension(source).Equals(".psd", StringComparison.OrdinalIgnoreCase)
        || Path.GetExtension(source).Equals(".psb", StringComparison.OrdinalIgnoreCase);

    /// <summary>Applies <paramref name="edit"/> to every frame and writes the same format as the source.</summary>
    /// <param name="source">Source image.</param>
    /// <param name="output">Output path (same extension as the source).</param>
    /// <param name="edit">The edit, e.g. resize or grayscale.</param>
    /// <param name="ct">Cancellation.</param>
    public static void Edit(string source, string output, Action<IMagickImage<byte>> edit, CancellationToken ct)
    {
        using var frames = Read(source);
        var format = frames[0].Format;
        var quality = frames[0].Quality; // keep the source's JPEG/WEBP quality instead of the encoder default
        if (frames.Count > 1 && format is MagickFormat.Gif or MagickFormat.WebP)
        {
            frames.Coalesce();
        }

        foreach (var frame in frames)
        {
            ct.ThrowIfCancellationRequested();
            edit(frame);
            if (quality > 0)
            {
                frame.Quality = quality;
            }
        }

        frames.Write(output, format);
    }

    private static MagickImageCollection Read(string source)
    {
        var frames = new MagickImageCollection();
        frames.Read(source);
        if (frames.Count == 0)
        {
            frames.Dispose();
            throw new InvalidOperationException("the file has no images");
        }

        return frames;
    }

    private static IMagickImage<byte> Largest(MagickImageCollection frames) =>
        frames.OrderByDescending(f => (long)f.Width * f.Height).First();

    private static void WriteIcon(IMagickImage<byte> source, string output)
    {
        using var oriented = source.Clone();
        oriented.AutoOrient();
        var largest = Math.Max(oriented.Width, oriented.Height);

        using var icon = new MagickImageCollection();
        foreach (var size in IconSizes.Where(s => s <= Math.Max(16u, largest)))
        {
            var frame = oriented.Clone();
            frame.BackgroundColor = MagickColors.Transparent;
            frame.Resize(new MagickGeometry(size, size)); // fits inside size×size, keeps the aspect ratio
            frame.Extent(size, size, Gravity.Center);     // pads to a square
            icon.Add(frame);
        }

        icon.Write(output, MagickFormat.Ico);
    }
}
