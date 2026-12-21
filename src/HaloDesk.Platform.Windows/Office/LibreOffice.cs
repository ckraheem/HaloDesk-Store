using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace HaloDesk.Platform.Windows.Office;

/// <summary>
/// Converts files with an installed LibreOffice, without a window. It gets its own profile, with macros and links to outside
/// content off, so it works next to a LibreOffice the user has open. The approach follows Filee (github.com/KnifeLemon/Filee, MIT).
/// </summary>
internal static class LibreOffice
{
    private const string ProfileSettings = """
        <?xml version="1.0" encoding="UTF-8"?>
        <oor:items xmlns:oor="http://openoffice.org/2001/registry" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
        <item oor:path="/org.openoffice.Office.Common/Security/Scripting"><prop oor:name="MacroSecurityLevel" oor:op="fuse"><value>3</value></prop></item>
        <item oor:path="/org.openoffice.Office.Common/Security/Scripting"><prop oor:name="DisableMacrosExecution" oor:op="fuse"><value>true</value></prop></item>
        <item oor:path="/org.openoffice.Office.Common/Security/Scripting"><prop oor:name="BlockUntrustedRefererLinks" oor:op="fuse"><value>true</value></prop></item>
        <item oor:path="/org.openoffice.Office.Writer/Content/Update"><prop oor:name="Link" oor:op="fuse"><value>2</value></prop></item>
        <item oor:path="/org.openoffice.Office.Calc/Content/Update"><prop oor:name="Link" oor:op="fuse"><value>1</value></prop></item>
        </oor:items>
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>Finds the LibreOffice command-line program.</summary>
    /// <returns>Its path, or <see langword="null"/> if LibreOffice is not installed.</returns>
    public static string? Find()
    {
        var folders = new[]
        {
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\LibreOffice\UNO\InstallPath", null, null) as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LibreOffice", "program"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "LibreOffice", "program"),
        };

        // soffice.com waits for the conversion to end; soffice.exe is its windowed twin.
        return folders.Where(f => !string.IsNullOrEmpty(f)).Select(f => Path.Combine(f!, "soffice.com")).FirstOrDefault(File.Exists);
    }

    /// <summary>Converts a file.</summary>
    /// <param name="soffice">Program from <see cref="Find"/>.</param>
    /// <param name="source">Source file.</param>
    /// <param name="output">Output file.</param>
    /// <param name="format">Output format.</param>
    /// <param name="folder">Empty temporary folder.</param>
    /// <param name="ct">Cancellation; stops LibreOffice.</param>
    /// <returns>A task.</returns>
    public static async Task ConvertAsync(string soffice, string source, string output, string format, string folder, CancellationToken ct)
    {
        var profile = Path.Combine(folder, "profile");
        Directory.CreateDirectory(Path.Combine(profile, "user"));
        await File.WriteAllTextAsync(Path.Combine(profile, "user", "registrymodifications.xcu"), ProfileSettings, new UTF8Encoding(false), ct).ConfigureAwait(false);
        var produced = Path.Combine(folder, "out");
        Directory.CreateDirectory(produced);

        var start = new ProcessStartInfo(soffice) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in Arguments(source, format, profile, produced))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("LibreOffice did not start");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Timeout);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("LibreOffice did not finish in time");
        }

        // LibreOffice reports success even when it could not read the file, so the output is what counts.
        var result = Directory.GetFiles(produced).FirstOrDefault()
            ?? throw new InvalidOperationException("LibreOffice could not read it (is it protected with a password?)");
        File.Move(result, output, overwrite: true);
    }

    /// <summary>Builds the command line.</summary>
    /// <param name="source">Source file.</param>
    /// <param name="format">Output format.</param>
    /// <param name="profile">Profile folder.</param>
    /// <param name="outputFolder">Output folder.</param>
    /// <returns>The arguments.</returns>
    internal static IReadOnlyList<string> Arguments(string source, string format, string profile, string outputFolder) =>
    [
        "-env:UserInstallation=" + new Uri(profile).AbsoluteUri,
        "--headless", "--norestore", "--nolockcheck", "--nodefault",
        "--convert-to", format,
        "--outdir", outputFolder,
        source,
    ];
}
