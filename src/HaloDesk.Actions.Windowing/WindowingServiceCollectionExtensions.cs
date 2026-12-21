using HaloDesk.Core.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Actions.Windowing;

/// <summary>Registers the Window Commander actions.</summary>
public static class WindowingServiceCollectionExtensions
{
    /// <summary>Adds the <c>window.*</c> actions.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddWindowingActions(this IServiceCollection services) => services
        .AddRadialAction<WindowSnapAction>()
        .AddRadialAction<WindowNextMonitorAction>()
        .AddRadialAction<WindowTopmostAction>()
        .AddRadialAction<WindowMaximizeAction>()
        .AddRadialAction<WindowMinimizeOthersAction>();
}
