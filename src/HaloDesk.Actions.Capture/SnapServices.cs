using HaloDesk.Core.Config;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Capture;

/// <summary>The services the capture windows use, bundled so windows do not need DI.</summary>
internal sealed class SnapServices
{
    public SnapServices(
        IScreenCapture screen,
        IWindowService windows,
        IToastService toast,
        IConfigStore config,
        IShellService shell,
        IProcessLauncher launcher,
        ILoggerFactory loggerFactory)
    {
        Screen = screen;
        Windows = windows;
        Toast = toast;
        Config = config;
        Shell = shell;
        Launcher = launcher;
        LoggerFactory = loggerFactory;
    }

    public IScreenCapture Screen { get; }

    public IWindowService Windows { get; }

    public IToastService Toast { get; }

    public IConfigStore Config { get; }

    public IShellService Shell { get; }

    public IProcessLauncher Launcher { get; }

    public ILoggerFactory LoggerFactory { get; }

    /// <summary>Gets or sets the clipboard (text from screen, color picker).</summary>
    public IClipboardService? Clipboard { get; set; }

    /// <summary>Gets or sets the viewer, when the app has one.</summary>
    public IContentViewer? Viewer { get; set; }

    /// <summary>Gets the folder Save writes to (from <c>captureFolder</c>; Pictures\HaloDesk by default).</summary>
    public string CaptureFolder =>
        CaptureNames.ResolveFolder(Config.Settings.CaptureFolder, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));

    /// <summary>Gets the palette for the current theme setting.</summary>
    public Editor.EditorPalette Palette => Editor.EditorPalette.Resolve(Config.Settings.Theme, Windows.AppsUseLightTheme());
}
