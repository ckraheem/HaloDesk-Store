using System.Diagnostics;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>An app with a window, offered when the ring editor asks for a program.</summary>
/// <param name="Name">Name people know.</param>
/// <param name="Process">Process name without .exe.</param>
/// <param name="Path">Its file, or <see langword="null"/> when Windows does not tell or the path changes with every update.</param>
internal sealed record OpenApp(string Name, string Process, string? Path)
{
    /// <summary>Lists the apps that have a window now, by name.</summary>
    /// <returns>The apps, without HaloDesk itself.</returns>
    public static IReadOnlyList<OpenApp> List()
    {
        var apps = new Dictionary<string, OpenApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == Environment.ProcessId || !HaloDesk.Platform.Windows.Windowing.WindowManager.IsOnTaskbar(process.MainWindowHandle) ||  apps.ContainsKey(process.ProcessName))
                    {
                        continue;
                    }

                    var known = RingWords.App(process.ProcessName);
                    apps[process.ProcessName] = new OpenApp(known, process.ProcessName, null);
                    if (process.MainModule?.FileName is { } path)
                    {
                        var described = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
                        apps[process.ProcessName] = new OpenApp(
                            known != process.ProcessName || string.IsNullOrEmpty(described) ? known : described,
                            process.ProcessName,
                            path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) ? null : path);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.IO.IOException or NotSupportedException)
                {
                    // It just closed, or runs as administrator; what is known so far is enough.
                }
            }
        }

        return [.. apps.Values.Where(a => a.Process is not ("ApplicationFrameHost" or "TextInputHost" or "SystemSettings")).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
