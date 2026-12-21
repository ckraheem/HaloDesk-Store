using HaloDesk.Core.Actions;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Actions.Viewer;

/// <summary>Registers the content viewer and <c>view.content</c>.</summary>
public static class ViewerServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IContentViewer"/> (WebView2) and the <c>view.content</c> action.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="folders">WebView2 profile and temporary page folders (under <c>%LocalAppData%\HaloDesk</c>).</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddViewer(this IServiceCollection services, ViewerFolders folders)
    {
        services.AddSingleton(folders);
        services.AddSingleton<IContentViewer, WebContentViewer>();
        services.AddRadialAction<ViewContentAction>();
        return services;
    }
}
