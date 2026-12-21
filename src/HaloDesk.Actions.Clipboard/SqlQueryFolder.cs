using System.Reflection;
using System.Text;

namespace HaloDesk.Actions.Clipboard;

/// <summary>
/// The folder of <c>.sql</c> files that <c>sql.lookup</c> slices name with <c>queryFile</c>, normally
/// <c>%AppData%\HaloDesk\queries</c>. A file is read on every use, so edits apply at once. A built-in sample with the same
/// name (<c>customer.sql</c>, <c>customers.sql</c>) is written the first time it is needed; an existing file is never overwritten.
/// </summary>
public sealed class SqlQueryFolder
{
    /// <summary>Largest query file read, in characters.</summary>
    public const int MaxLength = 1_000_000;

    private const string SamplePrefix = "HaloDesk.Actions.Clipboard.Queries.";

    /// <summary>Initializes a new instance of the <see cref="SqlQueryFolder"/> class.</summary>
    /// <param name="directory">Folder that relative file names resolve against.</param>
    public SqlQueryFolder(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
    }

    /// <summary>Gets the folder that relative file names resolve against.</summary>
    public string Directory { get; }

    /// <summary>Resolves <paramref name="file"/>: environment variables are expanded and relative names land in <see cref="Directory"/>.</summary>
    /// <param name="file">File name or path from the slice.</param>
    /// <returns>The full path.</returns>
    public string Resolve(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var expanded = Environment.ExpandEnvironmentVariables(file.Trim());
        return Path.GetFullPath(Path.IsPathRooted(expanded) ? expanded : Path.Combine(Directory, expanded));
    }

    /// <summary>Reads a query file, writing the built-in sample first when the file is missing and one exists.</summary>
    /// <param name="file">File name or path from the slice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The query, or <see langword="null"/> with the reason when it can't be read.</returns>
    public async Task<(string? Query, string? Error)> ReadAsync(string file, CancellationToken ct)
    {
        var path = Resolve(file);
        try
        {
            if (!File.Exists(path) && !await TryWriteSampleAsync(path, ct).ConfigureAwait(false))
            {
                return (null, $"Query file not found: {Path.GetFileName(path)}.");
            }

            if (new FileInfo(path).Length > MaxLength * 4L)
            {
                return (null, "The query file is too large.");
            }

            var text = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            return text.Length > MaxLength ? (null, "The query file is too large.") : (text, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, $"Couldn't read {Path.GetFileName(path)}: {ex.GetType().Name}.");
        }
    }

    /// <summary>Writes the built-in sample for <paramref name="file"/> when it is missing. Used by the Edit slice too.</summary>
    /// <param name="file">File name or path from the slice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The full path, which exists unless there is no sample with that name.</returns>
    public async Task<string> EnsureAsync(string file, CancellationToken ct)
    {
        var path = Resolve(file);
        if (!File.Exists(path))
        {
            await TryWriteSampleAsync(path, ct).ConfigureAwait(false);
        }

        return path;
    }

    private static async Task<bool> TryWriteSampleAsync(string path, CancellationToken ct)
    {
        using var sample = Assembly.GetExecutingAssembly().GetManifestResourceStream(SamplePrefix + Path.GetFileName(path).ToLowerInvariant());
        if (sample is null)
        {
            return false;
        }

        using var reader = new StreamReader(sample, Encoding.UTF8);
        var text = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            // CreateNew: a file written meanwhile (or by the user) is never replaced.
            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            await writer.WriteAsync(text.AsMemory(), ct).ConfigureAwait(false);
        }
        catch (IOException) when (File.Exists(path))
        {
        }

        return true;
    }
}
