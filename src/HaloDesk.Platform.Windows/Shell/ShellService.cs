using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.UI.Shell.Common;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>Shell operations implemented with <c>SHOpenFolderAndSelectItems</c>.</summary>
public sealed partial class ShellService : IShellService
{
    private readonly ILogger<ShellService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ShellService"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public ShellService(ILogger<ShellService> logger) => _logger = logger;

    /// <inheritdoc />
    public bool ShowInFolder(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var ok = true;

        // Shell calls need an STA; the caller may be a thread-pool thread.
        var thread = new Thread(() =>
        {
            foreach (var group in paths.GroupBy(p => Path.GetDirectoryName(p) ?? p, StringComparer.OrdinalIgnoreCase))
            {
                ok &= OpenAndSelect(group.Key, [.. group]);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return ok;
    }

    private unsafe bool OpenAndSelect(string folder, string[] files)
    {
        ITEMIDLIST* folderPidl = null;
        var children = new ITEMIDLIST*[files.Length];
        try
        {
            if (PInvoke.SHParseDisplayName(folder, null, out folderPidl, 0, out _).Failed)
            {
                return false;
            }

            var count = 0;
            foreach (var file in files)
            {
                if (PInvoke.SHParseDisplayName(file, null, out var child, 0, out _).Succeeded)
                {
                    children[count++] = child;
                }
            }

            fixed (ITEMIDLIST** childArray = children)
            {
                var hr = PInvoke.SHOpenFolderAndSelectItems(folderPidl, (uint)count, childArray, 0);
                if (hr.Failed)
                {
                    LogFailed(_logger, hr.Value);
                }

                return hr.Succeeded;
            }
        }
        finally
        {
            foreach (var child in children)
            {
                if (child is not null)
                {
                    PInvoke.ILFree(child);
                }
            }

            if (folderPidl is not null)
            {
                PInvoke.ILFree(folderPidl);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SHOpenFolderAndSelectItems failed with HRESULT 0x{Hresult:X8}")]
    private static partial void LogFailed(ILogger logger, int hresult);
}
