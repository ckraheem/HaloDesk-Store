using System.IO;
using System.Windows;
using System.Windows.Interop;
using HaloDesk.Core.Config;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Rect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Viewer;

/// <summary>
/// <see cref="IContentViewer"/> with WebView2. One browser environment (its profile in <c>%LocalAppData%\HaloDesk\WebView2</c>)
/// is shared by every viewer window; each window opens centered on the pointer, inside that monitor's work area.
/// </summary>
internal sealed partial class WebContentViewer : IContentViewer
{
    /// <summary>Preferred window size in DIPs (scaled by the monitor's DPI).</summary>
    private const int Width = 960;
    private const int Height = 700;

    private readonly IScreenCapture _screen;
    private readonly IWindowService _windows;
    private readonly IConfigStore _config;
    private readonly IClipboardService _clipboard;
    private readonly ILogger<WebContentViewer> _logger;
    private readonly string _userDataFolder;
    private readonly string _tempFolder;
    private Task<CoreWebView2Environment>? _environment;

    public WebContentViewer(
        IScreenCapture screen,
        IWindowService windows,
        IConfigStore config,
        IClipboardService clipboard,
        ILogger<WebContentViewer> logger,
        ViewerFolders folders)
    {
        _screen = screen;
        _windows = windows;
        _config = config;
        _clipboard = clipboard;
        _logger = logger;
        _userDataFolder = folders.UserData;
        _tempFolder = folders.Temp;
        CleanTempFolder();
    }

    /// <inheritdoc />
    public async Task<string?> ShowAsync(ViewerContent content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return "The viewer needs the HaloDesk window thread.";
        }

        return await dispatcher.InvokeAsync(() => OpenAsync(content)).Task.Unwrap().ConfigureAwait(false);
    }

    private async Task<string?> OpenAsync(ViewerContent content)
    {
        CoreWebView2Environment environment;
        try
        {
            _environment ??= CoreWebView2Environment.CreateAsync(null, _userDataFolder);
            environment = await _environment.ConfigureAwait(true);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            _environment = null;
            return "The viewer needs the Microsoft Edge WebView2 Runtime (part of Windows 11; download it from Microsoft for Windows 10).";
        }
#pragma warning disable CA1031 // Report, don't crash (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _environment = null;
            LogStartFailed(_logger, ex);
            return $"The viewer could not start: {ex.GetType().Name}.";
        }

        var theme = _config.Settings.Theme?.ToUpperInvariant();
        var dark = theme == "DARK" || (theme != "LIGHT" && !_windows.AppsUseLightTheme());
        var window = new ViewerWindow(content, dark, _clipboard, environment, _tempFolder);
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        _windows.SetDarkTitleBar(hwnd, dark);
        var bounds = Placement();
        if (bounds is { } rect)
        {
            _windows.SetBounds(hwnd, rect, topmost: false);
        }

        window.Show();
        if (bounds is { } again)
        {
            _windows.SetBounds(hwnd, again, topmost: false); // Show can apply WPF's own size after a DPI change.
        }

        window.Activate();
        _windows.BringToForeground(hwnd);
        var kind = ContentSniffer.Resolve(content);
        LogOpened(_logger, kind);
        return null;
    }

    /// <summary>Centers the window on the pointer, inside the work area of the monitor under it (physical pixels).</summary>
    private Rect? Placement()
    {
        var monitors = _screen.GetMonitors();
        if (monitors.Count == 0)
        {
            return null;
        }

        var cursor = _screen.GetCursorPosition();
        var monitor = MonitorInfo.ForRegion(monitors, new Rect(cursor.X, cursor.Y, 1, 1));
        var work = monitor.WorkArea;
        var width = (int)Math.Min(Width * monitor.Scale, work.Width * 0.92);
        var height = (int)Math.Min(Height * monitor.Scale, work.Height * 0.92);
        var left = Math.Clamp(cursor.X - (width / 2), work.Left, work.Left + work.Width - width);
        var top = Math.Clamp(cursor.Y - (height / 2), work.Top, work.Top + work.Height - height);
        return new Rect(left, top, width, height);
    }

    /// <summary>Deletes pages left over from a previous run (large pages are written there while shown).</summary>
    private void CleanTempFolder()
    {
        try
        {
            if (Directory.Exists(_tempFolder))
            {
                foreach (var file in Directory.EnumerateFiles(_tempFolder, "*.html"))
                {
                    File.Delete(file);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Viewer opened ({Kind})")]
    private static partial void LogOpened(ILogger logger, ContentKind kind);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The WebView2 viewer could not start")]
    private static partial void LogStartFailed(ILogger logger, Exception ex);
}

/// <summary>Folders the viewer uses.</summary>
/// <param name="UserData">WebView2 profile folder.</param>
/// <param name="Temp">Folder for pages too large to pass inline.</param>
public sealed record ViewerFolders(string UserData, string Temp);
