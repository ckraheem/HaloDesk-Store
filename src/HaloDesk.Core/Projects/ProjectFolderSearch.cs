namespace HaloDesk.Core.Projects;

/// <summary>
/// Finds a project folder by name under the project roots (for example <c>F:\source</c>): a folder with that name, or a
/// folder holding <c>name.sln</c> / <c>name.slnx</c>, at most two levels down. Skips hidden folders, <c>bin</c>, <c>obj</c>
/// and <c>node_modules</c>, and stops after a fixed number of folders so a huge root never stalls the ring.
/// </summary>
internal static class ProjectFolderSearch
{
    private const int MaxDepth = 2;
    private const int MaxFolders = 4000;
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "node_modules", "packages", ".git", ".vs" };

    /// <summary>Finds the folder of a project.</summary>
    /// <param name="name">Folder or solution name from a window title.</param>
    /// <param name="roots">Full paths of the folders to look in, in order.</param>
    /// <returns>The folder, or <see langword="null"/>.</returns>
    public static string? Find(string name, IEnumerable<string> roots)
    {
        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            var scanned = 0;
            var level = new List<string> { root };
            for (var depth = 0; depth <= MaxDepth && level.Count > 0; depth++)
            {
                var next = new List<string>();
                foreach (var folder in level)
                {
                    if (depth > 0 && Matches(folder, name))
                    {
                        return folder;
                    }

                    if (depth == 0 && HasSolution(folder, name))
                    {
                        return folder;
                    }

                    if (depth < MaxDepth && scanned < MaxFolders)
                    {
                        foreach (var child in Children(folder))
                        {
                            next.Add(child);
                            if (++scanned >= MaxFolders)
                            {
                                break;
                            }
                        }
                    }
                }

                level = next;
            }
        }

        return null;
    }

    private static bool Matches(string folder, string name) =>
        Path.GetFileName(folder).Equals(name, StringComparison.OrdinalIgnoreCase) || HasSolution(folder, name);

    private static bool HasSolution(string folder, string name) =>
        File.Exists(Path.Combine(folder, name + ".sln")) || File.Exists(Path.Combine(folder, name + ".slnx"));

    private static List<string> Children(string folder)
    {
        try
        {
            return new DirectoryInfo(folder)
                .EnumerateDirectories("*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint })
                .Where(d => !Skipped.Contains(d.Name) && !d.Name.StartsWith('.'))
                .Select(d => d.FullName)
                .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }
}
