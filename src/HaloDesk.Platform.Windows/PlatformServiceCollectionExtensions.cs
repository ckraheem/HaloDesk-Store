using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Capture;
using HaloDesk.Platform.Windows.Clipboard;
using HaloDesk.Platform.Windows.Hotkeys;
using HaloDesk.Platform.Windows.Input;
using HaloDesk.Platform.Windows.Interop;
using HaloDesk.Platform.Windows.Processes;
using HaloDesk.Platform.Windows.Shell;
using HaloDesk.Platform.Windows.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Platform.Windows;

/// <summary>Registers the Windows implementations of HaloDesk's platform services.</summary>
public static class PlatformServiceCollectionExtensions
{
    /// <summary>Adds the Windows platform services. The <see cref="MessageWindow"/> must be resolved first on the UI thread.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddWindowsPlatform(this IServiceCollection services)
    {
        services.AddSingleton<MessageWindow>();
        services.AddSingleton<IHotkeyService, HotkeyService>();
        services.AddSingleton<IForegroundCapture, ForegroundCapture>();
        services.AddSingleton<IFocusService, FocusService>();
        services.AddSingleton<IClipboardService, Win32ClipboardService>();
        services.AddSingleton<IClipboardMonitor, ClipboardMonitor>();
        services.AddSingleton<IInputSimulator, Win32InputSimulator>();
        services.AddSingleton<IProcessLauncher, ProcessLauncher>();
        services.AddSingleton<IShellService, ShellService>();
        services.AddSingleton<IExplorerSelection, ExplorerSelection>();
        services.AddSingleton<IVisualStudioProbe, VisualStudioProbe>();
        services.AddSingleton<IScreenCapture, ScreenCapture>();
        services.AddSingleton<IWindowService, WindowService>();
        services.AddSingleton<IWindowManager, WindowManager>();
        services.AddSingleton<IMouseTrigger, MouseTrigger>();
        services.AddSingleton<IStartupRegistration, StartupRegistration>();
        return services;
    }
}
