using HaloDesk.Core.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Actions.Builtin;

/// <summary>Registers the built-in launch, snippet, selected-file and command actions.</summary>
public static class BuiltinActionsServiceCollectionExtensions
{
    /// <summary>Adds the launch, snippet, selected-file and command actions.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddBuiltinActions(this IServiceCollection services) => services
        .AddRadialAction<LaunchAppAction>()
        .AddRadialAction<LaunchPathAction>()
        .AddRadialAction<LaunchUrlAction>()
        .AddRadialAction<SnippetCopyAction>()
        .AddRadialAction<SnippetPasteAction>()
        .AddRadialAction<FilesOpenAction>()
        .AddRadialAction<FilesCopyPathsAction>()
        .AddRadialAction<FilesShowInFolderAction>()
        .AddRadialAction<FilesZipAction>()
        .AddRadialAction<CmdRunAction>()
        .AddRadialAction<SqlCopyAction>();
}
