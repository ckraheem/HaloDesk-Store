using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Actions.Capture;

/// <summary>Registers the Snap &amp; Mark capture actions.</summary>
public static class CaptureServiceCollectionExtensions
{
    /// <summary>Adds <c>capture.region</c>, <c>capture.screen</c>, <c>capture.window</c>, <c>capture.text</c> and <c>capture.color</c>.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddCaptureActions(this IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var snap = ActivatorUtilities.CreateInstance<SnapServices>(sp);
            snap.Clipboard = sp.GetService<IClipboardService>();
            snap.Viewer = sp.GetService<IContentViewer>();
            return snap;
        });
        services.AddSingleton<SnapService>();
        services.AddSingleton<IRadialAction>(sp => new CaptureRegionAction(sp.GetRequiredService<SnapService>()));
        services.AddSingleton<IRadialAction>(sp => new CaptureScreenAction(sp.GetRequiredService<SnapService>()));
        services.AddSingleton<IRadialAction>(sp => new CaptureWindowAction(sp.GetRequiredService<SnapService>()));
        services.AddSingleton<IRadialAction>(sp => new CaptureTextAction(sp.GetRequiredService<SnapService>()));
        services.AddSingleton<IRadialAction>(sp => new CaptureColorAction(sp.GetRequiredService<SnapService>()));
        return services;
    }
}
