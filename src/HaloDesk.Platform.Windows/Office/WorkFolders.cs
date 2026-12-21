namespace HaloDesk.Platform.Windows.Office;

/// <summary>Cleans up temporary folders.</summary>
internal static class WorkFolders
{
    /// <summary>Deletes a folder made by <see cref="OfficeApps.CreateWorkFolder"/>. Never throws.</summary>
    /// <param name="folder">Folder.</param>
    public static void Delete(string? folder)
    {
        if (folder is null)
        {
            return;
        }

        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a file still held by the office suite stays behind.
        }
    }
}
