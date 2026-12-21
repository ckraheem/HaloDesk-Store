using System.IO;

namespace HaloDesk.App.Hosting;

/// <summary>
/// Well-known HaloDesk folders. The Store app keeps its data in its own package folder: Windows would otherwise redirect
/// <c>%AppData%</c> to a private copy that Explorer, editors and Office cannot see.
/// </summary>
internal static class AppPaths
{
    /// <summary>Gets the config folder: <c>%AppData%\HaloDesk</c>, or <c>LocalState\Config</c> of the Store package.</summary>
    public static string ConfigDirectory { get; } = StorePackage.DataFolder is { } folder
        ? Path.Combine(folder, "Config")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HaloDesk");

    /// <summary>Gets the local data folder: <c>%LocalAppData%\HaloDesk</c>, or <c>LocalState\Data</c> of the Store package.</summary>
    public static string LocalDirectory { get; } = StorePackage.DataFolder is { } folder
        ? Path.Combine(folder, "Data")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaloDesk");

    /// <summary>Gets the folder of SQL lookup query files, <c>queries</c> in the config folder.</summary>
    public static string QueriesDirectory { get; } = Path.Combine(ConfigDirectory, "queries");

    /// <summary>Gets the clipboard history database.</summary>
    public static string ClipboardDatabase { get; } = Path.Combine(LocalDirectory, "clipboard.db");

    /// <summary>Gets the optional focus session log.</summary>
    public static string FocusLog { get; } = Path.Combine(LocalDirectory, "focus-log.csv");

    /// <summary>Gets the marker written once the first-run tour has been shown.</summary>
    public static string TourShownMarker { get; } = Path.Combine(LocalDirectory, "tour-shown");

    /// <summary>Gets the viewer's WebView2 profile.</summary>
    public static string WebViewData { get; } = Path.Combine(LocalDirectory, "WebView2");

    /// <summary>Gets the folder for viewer pages too large to pass inline.</summary>
    public static string ViewerPages { get; } = Path.Combine(LocalDirectory, "viewer");

    /// <summary>Gets the folder for secrets protected with DPAPI.</summary>
    public static string SecretsDirectory { get; } = Path.Combine(LocalDirectory, "secrets");

    /// <summary>Gets the log folder.</summary>
    public static string LogsDirectory { get; } = Path.Combine(LocalDirectory, "logs");

    /// <summary>Gets the folder for temporary files shared with the office suite.</summary>
    public static string WorkDirectory { get; } = Path.Combine(LocalDirectory, "work");
}
