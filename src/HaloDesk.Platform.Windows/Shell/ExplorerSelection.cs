using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;
using ComServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>
/// Reads the Explorer/Desktop selection through Shell COM: <c>ShellWindows</c> → the browser whose window matches the
/// foreground window (the active tab on Windows 11) → <c>IShellBrowser</c> → active <c>IFolderView</c> → selected items.
/// Runs on a dedicated STA thread with a timeout and releases every COM object it touches.
/// </summary>
public sealed partial class ExplorerSelection : IExplorerSelection
{
    private const int MaxItems = 1000;
    private const uint MaxNamedScan = 20_000; // Items looked at to find the one under the pointer.
    private static readonly Guid IidShellBrowser = typeof(IShellBrowserMinimal).GUID;
    private static readonly Guid IidShellItemArray = typeof(IShellItemArray).GUID;

    private readonly ILogger<ExplorerSelection> _logger;

    /// <summary>Initializes a new instance of the <see cref="ExplorerSelection"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public ExplorerSelection(ILogger<ExplorerSelection> logger) => _logger = logger;

    /// <inheritdoc />
    public bool IsShellWindow(string windowClass) => IsExplorer(windowClass) || IsDesktop(windowClass);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetSelectedFilesAsync(nint hwnd, string windowClass, TimeSpan timeout)
    {
        if (!IsShellWindow(windowClass))
        {
            return [];
        }

        var completion = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.TrySetResult(Read((HWND)hwnd, IsDesktop(windowClass)));
            }
#pragma warning disable CA1031 // Any shell failure means "no selection"; it must never surface as a crash.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(_logger, ex);
                completion.TrySetResult([]);
            }
        })
        {
            IsBackground = true,
            Name = "HaloDesk Explorer selection",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            return await completion.Task.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The STA thread finishes (and releases its COM objects) on its own; we just stop waiting.
            LogTimedOut(_logger, timeout.TotalMilliseconds);
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<string?> GetItemAtAsync(nint hwnd, string windowClass, int x, int y, TimeSpan timeout)
    {
        if (!IsShellWindow(windowClass))
        {
            return null;
        }

        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                // UI Automation names the item under the pointer as Explorer shows it; the view maps that name to a path.
                var name = ItemNameAt(x, y);
                completion.TrySetResult(name is null ? null : Read((HWND)hwnd, IsDesktop(windowClass), name).FirstOrDefault());
            }
#pragma warning disable CA1031 // Any shell failure means "no item"; it must never surface as a crash.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(_logger, ex);
                completion.TrySetResult(null);
            }
        })
        {
            IsBackground = true,
            Name = "HaloDesk Explorer item",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            return await completion.Task.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            LogTimedOut(_logger, timeout.TotalMilliseconds);
            return null;
        }
    }

    /// <summary>The name of the file or folder item under a screen point (physical pixels), or <see langword="null"/>.</summary>
    private static string? ItemNameAt(int x, int y)
    {
        IUIAutomation? automation = null;
        IUIAutomationElement? element = null;
        IUIAutomationTreeWalker? walker = null;
        try
        {
            automation = (IUIAutomation)new CUIAutomation();
            element = automation.ElementFromPoint(new System.Drawing.Point(x, y));
            walker = automation.ControlViewWalker;

            // The point may be on the item's label or icon; the item itself is a list item a few levels up.
            for (var depth = 0; element is not null && depth < 6; depth++)
            {
                if (element.CurrentControlType is UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId or UIA_CONTROLTYPE_ID.UIA_DataItemControlTypeId)
                {
                    var name = element.CurrentName.ToString();
                    return string.IsNullOrEmpty(name) ? null : name;
                }

                var parent = walker.GetParentElement(element);
                Release(element);
                element = parent;
            }

            return null;
        }
        finally
        {
            Release(element);
            Release(walker);
            Release(automation);
        }
    }

    private static unsafe string? DisplayName(IShellItem item, SIGDN kind)
    {
        try
        {
            item.GetDisplayName(kind, out var name);
            try
            {
                return name.ToString();
            }
            finally
            {
                PInvoke.CoTaskMemFree(name);
            }
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static bool IsExplorer(string windowClass) => windowClass is "CabinetWClass" or "ExploreWClass";

    private static bool IsDesktop(string windowClass) => windowClass is "Progman" or "WorkerW";

    private static List<string> Read(HWND foreground, bool desktop, string? onlyNamed = null)
    {
        var shellWindows = (IShellWindows)new ShellWindows();
        try
        {
            if (desktop)
            {
                object location = 0; // CSIDL_DESKTOP
                object root = null!;
                var dispatch = shellWindows.FindWindowSW(
                    in location,
                    in root,
                    ShellWindowTypeConstants.SWC_DESKTOP,
                    out _,
                    ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH);
                return dispatch is null ? [] : ReadFromBrowserObject(dispatch, static _ => true, onlyNamed) ?? [];
            }

            // On Windows 11 one Explorer window hosts several tabs; only the visible tab's view is the one the user sees.
            var activeTab = PInvoke.FindWindowEx(foreground, HWND.Null, "ShellTabWindowClass", null);
            var count = shellWindows.Count;
            for (var i = 0; i < count; i++)
            {
                object? item = null;
                try
                {
                    item = shellWindows.Item(i);
                    if (item is null)
                    {
                        continue;
                    }

                    var selection = ReadFromBrowserObject(item, browserWindow =>
                        activeTab.IsNull
                            ? PInvoke.GetAncestor(browserWindow, GET_ANCESTOR_FLAGS.GA_ROOT) == foreground
                            : browserWindow == activeTab,
                        onlyNamed);
                    if (selection is not null)
                    {
                        return selection;
                    }
                }
                finally
                {
                    Release(item);
                }
            }

            return [];
        }
        finally
        {
            Release(shellWindows);
        }
    }

    /// <summary>Returns the selection of a ShellWindows entry, or <see langword="null"/> if its window does not match.</summary>
    private static unsafe List<string>? ReadFromBrowserObject(object browserObject, Func<HWND, bool> isTarget, string? onlyNamed)
    {
        if (browserObject is not ComServiceProvider provider)
        {
            return null;
        }

        IShellBrowserMinimal? browser = null;
        object? view = null;
        IShellItemArray? items = null;
        var matched = false;
        try
        {
            var service = PInvoke.SID_STopLevelBrowser;
            var iid = IidShellBrowser;
            provider.QueryService(&service, &iid, out var browserObj);
            browser = (IShellBrowserMinimal)TakeObject(browserObj);

            Marshal.ThrowExceptionForHR(browser.GetWindow(out var browserWindow));
            matched = isTarget((HWND)browserWindow);
            if (!matched)
            {
                return null;
            }

            Marshal.ThrowExceptionForHR(browser.QueryActiveShellView(out view));
            if (view is not IFolderView folderView)
            {
                return [];
            }

            var itemsIid = IidShellItemArray;
            folderView.Items(onlyNamed is null ? _SVGIO.SVGIO_SELECTION : _SVGIO.SVGIO_ALLVIEW, &itemsIid, out var itemsObj);
            items = (IShellItemArray)TakeObject(itemsObj);
            return Paths(items, onlyNamed);
        }
        catch (COMException)
        {
            // Not a shell browser, nothing selected (Items fails on an empty selection), or a view without files (Home, This PC).
            return matched ? [] : null;
        }
        finally
        {
            Release(items);
            Release(view);
            Release(browser);
        }
    }

    /// <summary>Wraps a raw COM pointer in a runtime-callable wrapper and drops the raw reference.</summary>
    private static unsafe object TakeObject(void* pointer)
    {
        try
        {
            return Marshal.GetObjectForIUnknown((nint)pointer);
        }
        finally
        {
            Marshal.Release((nint)pointer);
        }
    }

    /// <summary>The items' file-system paths; with <paramref name="onlyNamed"/>, only the item shown under that name.</summary>
    private static unsafe List<string> Paths(IShellItemArray items, string? onlyNamed)
    {
        items.GetCount(out var count);
        if (onlyNamed is not null)
        {
            count = Math.Min(count, MaxNamedScan);
        }

        var paths = new List<string>((int)Math.Min(count, MaxItems));
        for (uint i = 0; i < count && i < MaxItems; i++)
        {
            IShellItem? item = null;
            try
            {
                items.GetItemAt(i, out item);
                if (onlyNamed is not null && !string.Equals(DisplayName(item, SIGDN.SIGDN_NORMALDISPLAY), onlyNamed, StringComparison.Ordinal))
                {
                    continue;
                }

                item.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out var name);
                try
                {
                    paths.Add(name.ToString());
                }
                finally
                {
                    PInvoke.CoTaskMemFree(name);
                }
            }
            catch (COMException)
            {
                // Virtual items (Control Panel, This PC, …) have no file-system path; skip them.
            }
            finally
            {
                Release(item);
            }
        }

        return paths;
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Reading the Explorer selection failed")]
    private static partial void LogFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Explorer selection timed out after {TimeoutMs} ms; using an empty selection")]
    private static partial void LogTimedOut(ILogger logger, double timeoutMs);
}
