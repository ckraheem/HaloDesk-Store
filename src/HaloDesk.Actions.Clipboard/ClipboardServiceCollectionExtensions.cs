using HaloDesk.Actions.Clipboard.History;
using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.DependencyInjection;

namespace HaloDesk.Actions.Clipboard;

/// <summary>Registers clipboard history, its ring provider and the clipboard transform actions.</summary>
public static class ClipboardServiceCollectionExtensions
{
    /// <summary>Gets every built-in transform, in ring order.</summary>
    public static IReadOnlyList<ITextTransform> Transforms { get; } =
    [
        new FormatJsonTransform(),
        new MinifyJsonTransform(),
        new FormatSqlTransform(),
        new SqlInListTransform(),
        new SqlCommentTransform(),
        new Base64EncodeTransform(),
        new Base64DecodeTransform(),
        new UrlEncodeTransform(),
        new UrlDecodeTransform(),
        new UpperCaseTransform(),
        new LowerCaseTransform(),
        new TitleCaseTransform(),
        new TrimWhitespaceTransform(),
        new PlainTextTransform(),
        new NewGuidTransform(),
        new UnixTimeTransform(),
        new JwtDecodeTransform(),
    ];

    /// <summary>Adds clipboard history (stored at <paramref name="databasePath"/>), the clipboard actions and the SQL lookups.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="databasePath">SQLite file, normally under <c>%LocalAppData%</c> so it never roams.</param>
    /// <param name="queriesDirectory">Folder of <c>sql.lookup</c> query files, normally <c>%AppData%\HaloDesk\queries</c>.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddClipboardActions(this IServiceCollection services, string databasePath, string queriesDirectory)
    {
        services.AddSingleton(new SqlQueryFolder(queriesDirectory));
        services.AddSingleton(_ => new ClipboardHistoryStore(databasePath));
        services.AddSingleton<ClipboardHistoryService>();
        services.AddSingleton<IRingItemProvider>(sp => sp.GetRequiredService<ClipboardHistoryService>());
        services.AddRadialAction<PasteHistoryAction>();
        services.AddRadialAction<SqlLookupAction>();
        services.AddRadialAction<SqlEditQueryAction>();

        foreach (var transform in Transforms)
        {
            services.AddSingleton<IRadialAction>(sp => new TextTransformAction(
                transform,
                sp.GetRequiredService<IClipboardService>(),
                sp.GetRequiredService<IInputSimulator>(),
                sp.GetService<IContentViewer>()));
        }

        return services;
    }
}
