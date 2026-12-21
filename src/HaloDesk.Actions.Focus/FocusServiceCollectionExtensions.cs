using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Focus;
using HaloDesk.Core.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Focus;

/// <summary>Registers the Focus Dial: one shared timer, its notifier and the <c>focus.*</c> actions.</summary>
public static class FocusServiceCollectionExtensions
{
    /// <summary>Adds the Focus Dial.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="logPath">Where completed sessions are logged when <c>focusLog</c> is on.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFocusActions(this IServiceCollection services, string logPath)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<FocusTimer>();
        services.AddSingleton<IFocusTimer>(sp => sp.GetRequiredService<FocusTimer>());
        services.AddSingleton(sp => new FocusNotifier(
            sp.GetRequiredService<IFocusTimer>(),
            sp.GetRequiredService<IToastService>(),
            sp.GetRequiredService<IConfigStore>(),
            logPath,
            sp.GetRequiredService<ILogger<FocusNotifier>>()));
        return services
            .AddRadialAction<FocusStartAction>()
            .AddRadialAction<FocusPauseAction>()
            .AddRadialAction<FocusStopAction>();
    }
}
