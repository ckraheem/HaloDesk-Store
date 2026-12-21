using HaloDesk.Actions.Ai;
using HaloDesk.Actions.Builtin;
using HaloDesk.Actions.Capture;
using HaloDesk.Actions.Clipboard;
using HaloDesk.Actions.FileConvert;
using HaloDesk.Actions.Focus;
using HaloDesk.Actions.Viewer;
using HaloDesk.Actions.Windowing;
using HaloDesk.App.Execution;
using HaloDesk.App.Notifications;
using HaloDesk.App.Overlay;
using HaloDesk.App.Settings;
using HaloDesk.App.Shell;
using HaloDesk.App.Tray;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Projects;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows;
using HaloDesk.Platform.Windows.Office;
using HaloDesk.Platform.Windows.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace HaloDesk.App.Hosting;

/// <summary>Composition root: builds the Generic Host and registers every service.</summary>
internal static class AppHost
{
    /// <summary>Builds the host.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The host (not started).</returns>
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ApplicationName = "HaloDesk",
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Services.AddSerilog(dispose: false);
        builder.Services.AddSingleton<ConfigStore>(sp => new ConfigStore(AppPaths.ConfigDirectory, sp.GetRequiredService<ILogger<ConfigStore>>()));
        builder.Services.AddSingleton<IConfigStore>(sp => sp.GetRequiredService<ConfigStore>());
        builder.Services.AddSingleton<IRingResolver, RingResolver>();
        builder.Services.AddSingleton<IProjectFolderResolver, ProjectFolderResolver>();

        // Platform + actions
        builder.Services.AddWindowsPlatform();
        builder.Services.AddSingleton<IOfficeApps>(_ => new OfficeApps(AppPaths.WorkDirectory));
        if (StorePackage.IsPackaged)
        {
            builder.Services.AddSingleton<IStartupRegistration, StoreStartup>(); // replaces the Run key
        }

        builder.Services.AddActionRegistry();
        builder.Services.AddBuiltinActions();
        builder.Services.AddClipboardActions(AppPaths.ClipboardDatabase, AppPaths.QueriesDirectory);
        builder.Services.AddFileConvertActions();
        builder.Services.AddCaptureActions();
        builder.Services.AddWindowingActions();
        builder.Services.AddFocusActions(AppPaths.FocusLog);
        builder.Services.AddViewer(new ViewerFolders(AppPaths.WebViewData, AppPaths.ViewerPages));
        builder.Services.AddSingleton<ISecretStore>(new DpapiSecretStore(AppPaths.SecretsDirectory));
        builder.Services.AddAiActions();

        // Shell
        builder.Services.AddSingleton<ToastService>();
        builder.Services.AddSingleton<IToastService>(sp => sp.GetRequiredService<ToastService>());
        builder.Services.AddSingleton<IConfirmationService, BubbleConfirmationService>();
        builder.Services.AddSingleton<ActionRunner>();
        builder.Services.AddSingleton<OverlayViewModel>();
        builder.Services.AddSingleton<OverlayController>();
        builder.Services.AddSingleton<RingEditorViewModel>();
        builder.Services.AddSingleton<PresetsViewModel>();
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton<TrayViewModel>();
        builder.Services.AddSingleton<TrayIconHost>();
        builder.Services.AddSingleton<IdleTrimmer>();
        builder.Services.AddSingleton<ShellController>();

        return builder.Build();
    }
}
