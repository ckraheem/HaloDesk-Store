using System.IO.Compression;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Files;

namespace HaloDesk.Actions.Builtin;

/// <summary>
/// <c>files.zip</c>: packs the selected files and folders into one ZIP next to them. One item gives
/// <c>photo (zipped).zip</c>; several give <c>FolderName (zipped).zip</c>. Never overwrites: a taken name gets a number.
/// </summary>
public sealed class FilesZipAction : IRadialAction
{
    private const string Suffix = "zipped";

    /// <inheritdoc />
    public string Id => "files.zip";

    /// <inheritdoc />
    public string Title => "Zip";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => context is { SelectedFiles.Count: > 0 };

    /// <summary>Gets the path the ZIP is named after: the item itself, or its folder when several are selected.</summary>
    /// <param name="items">Selected paths.</param>
    /// <returns>A path whose name and folder decide the ZIP's name and location.</returns>
    public static string NameSource(IReadOnlyList<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var first = Path.TrimEndingDirectorySeparator(items[0]);
        if (items.Count == 1)
        {
            return first;
        }

        // Several items: name it after the folder they are in, saved in that folder.
        var folder = Path.GetDirectoryName(first) ?? first;
        return Path.Combine(folder, (Path.GetFileName(folder) is { Length: > 0 } name ? name : "Archive") + ".zip");
    }

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        var items = context.SelectedFiles.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (items.Count == 0)
        {
            return ActionResult.Fail("Select files or folders in Explorer first.");
        }

        string? output = null;
        try
        {
            output = OutputPaths.Reserve(NameSource(items), ".zip", Suffix);
            var target = output;
            await Task.Run(() => Write(target, items, ct), ct).ConfigureAwait(false);
            return new ActionResult(true, $"Zipped to {Path.GetFileName(output)}", output);
        }
        catch (OperationCanceledException)
        {
            OutputPaths.Release(output);
            return ActionResult.Fail("Zip cancelled.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            OutputPaths.Release(output);
            return ActionResult.Fail($"Could not zip: {ex.Message}");
        }
    }

    private static void Write(string output, IReadOnlyList<string> items, CancellationToken ct)
    {
        using var stream = new FileStream(output, FileMode.Create, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            if (File.Exists(item))
            {
                zip.CreateEntryFromFile(item, Path.GetFileName(item), CompressionLevel.Optimal);
                continue;
            }

            // A folder keeps its name and structure inside the ZIP.
            var root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(item)) ?? item;
            foreach (var file in Directory.EnumerateFiles(item, "*", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                if (string.Equals(file, output, StringComparison.OrdinalIgnoreCase))
                {
                    continue; // The ZIP being written may sit inside a selected folder.
                }

                var entry = Path.GetRelativePath(root, file).Replace('\\', '/');
                zip.CreateEntryFromFile(file, entry, CompressionLevel.Optimal);
            }
        }
    }
}
