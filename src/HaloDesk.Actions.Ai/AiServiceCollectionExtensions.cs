using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Ai;

/// <summary>Registers Ask AI.</summary>
public static class AiServiceCollectionExtensions
{
    /// <summary>Adds the <c>ai.ask</c> action. Needs an <see cref="ISecretStore"/> for the key.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddAiActions(this IServiceCollection services)
    {
        services.AddSingleton<IRadialAction>(sp => new AskAiAction(
            sp.GetRequiredService<IConfigStore>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IClipboardService>(),
            sp.GetRequiredService<IInputSimulator>(),
            sp.GetRequiredService<IToastService>(),
            sp.GetRequiredService<ILogger<AskAiAction>>(),
            sp.GetService<IContentViewer>()));
        return services;
    }
}
