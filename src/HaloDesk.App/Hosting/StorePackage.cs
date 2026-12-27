using Windows.ApplicationModel;
using Windows.Storage;

namespace HaloDesk.App.Hosting;

/// <summary>Whether HaloDesk runs as the installed Store (MSIX) package.</summary>
internal static class StorePackage
{
    /// <summary>Environment variable with a data folder for test runs, so they leave the user's own rings and history alone.</summary>
    public const string TestDataVariable = "HALODESK_DATA";

    private static readonly string? PackageFolder = FindDataFolder();

    /// <summary>Gets the package's own data folder (or the test folder), or <see langword="null"/> when run from a build folder.</summary>
    public static string? DataFolder { get; } = PackageFolder ?? (Environment.GetEnvironmentVariable(TestDataVariable) is { Length: > 0 } test ? test : null);

    /// <summary>Gets an ending for the app id, so a copy with a test folder runs beside the user's own copy; empty otherwise.</summary>
    public static string TestSuffix { get; } = PackageFolder is null && DataFolder is { } folder
        ? "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folder.ToUpperInvariant())), 0, 6)
        : string.Empty;

    /// <summary>Gets a value indicating whether this is the installed package.</summary>
    public static bool IsPackaged => PackageFolder is not null;

    private static string? FindDataFolder()
    {
        try
        {
            _ = Package.Current.Id;
            return ApplicationData.Current.LocalFolder.Path;
        }
        catch (InvalidOperationException)
        {
            return null; // no package identity
        }
    }
}
