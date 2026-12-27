using System.Runtime.InteropServices;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>An app from the Start menu.</summary>
/// <param name="Name">Its name there.</param>
/// <param name="Path">What starts it: its .exe, or <c>shell:AppsFolder\…</c> for apps from the Store.</param>
/// <param name="Process">Process name without .exe, or <see langword="null"/> for apps from the Store.</param>
public sealed record InstalledApp(string Name, string Path, string? Process);

/// <summary>Reads the Start menu's list of apps, so people pick a name instead of looking for a file.</summary>
public static class InstalledApps
{
    private const string Folder = "shell:AppsFolder";
    private static readonly string[] NotApps = ["uninstall", "readme", "read me", "release notes", "documentation", "website", "manual", "license"];

    /// <summary>Lists the apps by name. Takes about a second, so it runs on a thread of its own (the shell wants an STA thread).</summary>
    /// <returns>The apps; empty when the shell does not answer.</returns>
    public static Task<IReadOnlyList<InstalledApp>> ListAsync()
    {
        var done = new TaskCompletionSource<IReadOnlyList<InstalledApp>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(Read());
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or MissingMethodException)
            {
                done.SetResult([]);
            }
        })
        { IsBackground = true, Name = "HaloDesk app list" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    private static List<InstalledApp> Read()
    {
        var apps = new Dictionary<string, InstalledApp>(StringComparer.CurrentCultureIgnoreCase);
        if (Type.GetTypeFromProgID("Shell.Application") is not { } type || Activator.CreateInstance(type) is not { } shell)
        {
            return [];
        }

        try
        {
            dynamic folder = ((dynamic)shell).NameSpace(Folder);
            foreach (dynamic item in folder.Items())
            {
                string name = item.Name;
                string id = item.Path;
                var target = item.ExtendedProperty("System.Link.TargetParsingPath") as string;
                Marshal.FinalReleaseComObject(item);
                if (string.IsNullOrWhiteSpace(name) || NotApps.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (target is not null && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                {
                    apps.TryAdd(name, new InstalledApp(name, target, System.IO.Path.GetFileNameWithoutExtension(target)));
                }
                else if (id.Contains('!', StringComparison.Ordinal))
                {
                    apps.TryAdd(name, new InstalledApp(name, $@"{Folder}\{id}", null));
                }
            }

            Marshal.FinalReleaseComObject(folder);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }

        return [.. apps.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
