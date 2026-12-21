namespace HaloDesk.Actions.FileConvert;

/// <summary>File extensions each conversion family accepts.</summary>
public static class FileTypes
{
    /// <summary>Images Magick.NET can read.</summary>
    public static readonly IReadOnlySet<string> Images = Set(".png", ".jpg", ".jpeg", ".jfif", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".heic", ".heif", ".avif", ".jxl", ".svg", ".psd", ".tga");

    /// <summary>Word documents.</summary>
    public static readonly IReadOnlySet<string> Word = Set(".docx", ".doc", ".rtf", ".dotx", ".docm");

    /// <summary>Excel workbooks.</summary>
    public static readonly IReadOnlySet<string> Excel = Set(".xlsx", ".xls", ".xlsm");

    /// <summary>PowerPoint presentations.</summary>
    public static readonly IReadOnlySet<string> PowerPoint = Set(".pptx");

    /// <summary>PDF documents.</summary>
    public static readonly IReadOnlySet<string> Pdf = Set(".pdf");

    /// <summary>Videos ffmpeg can read.</summary>
    public static readonly IReadOnlySet<string> Video = Set(".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".m4v", ".flv");

    /// <summary>Returns the files whose extension is in <paramref name="set"/>.</summary>
    /// <param name="files">Selected files.</param>
    /// <param name="set">Accepted extensions.</param>
    /// <returns>The matching files.</returns>
    public static IReadOnlyList<string> Matching(IReadOnlyList<string> files, IReadOnlySet<string> set)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.Where(f => set.Contains(Path.GetExtension(f))).ToList();
    }

    /// <summary>Returns whether every file is in <paramref name="set"/> (and there is at least one).</summary>
    /// <param name="files">Selected files.</param>
    /// <param name="set">Accepted extensions.</param>
    /// <returns><see langword="true"/> if all files match.</returns>
    public static bool All(IReadOnlyList<string> files, IReadOnlySet<string> set) =>
        files is { Count: > 0 } && files.All(f => set.Contains(Path.GetExtension(f)));

    private static HashSet<string> Set(params string[] extensions) => new(extensions, StringComparer.OrdinalIgnoreCase);
}
