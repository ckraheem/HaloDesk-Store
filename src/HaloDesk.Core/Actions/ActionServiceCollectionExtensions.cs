using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HaloDesk.Core.Actions;

/// <summary>DI helpers for registering actions.</summary>
public static class ActionServiceCollectionExtensions
{
    /// <summary>Registers an action plugin as a singleton <see cref="IRadialAction"/>.</summary>
    /// <typeparam name="T">Action type.</typeparam>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddRadialAction<T>(this IServiceCollection services)
        where T : class, IRadialAction
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IRadialAction, T>());
        return services;
    }

    /// <summary>Registers the <see cref="IActionRegistry"/>.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddActionRegistry(this IServiceCollection services)
    {
        services.TryAddSingleton<IActionRegistry, ActionRegistry>();
        return services;
    }
}
