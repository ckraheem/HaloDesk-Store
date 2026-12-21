using System.Windows;
using HaloDesk.Core.Config;

namespace HaloDesk.App.Theming;

/// <summary>Applies WPF's Fluent styles to HaloDesk's ordinary windows (Settings, tour), following the theme setting.</summary>
internal static class FluentTheme
{
    /// <summary>Sets <paramref name="window"/>'s Fluent theme: light, dark, or the Windows app theme.</summary>
    /// <param name="window">Window.</param>
    /// <param name="settings">Settings holding the theme.</param>
    public static void Apply(Window window, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(settings);
#pragma warning disable WPF0001 // ThemeMode is marked experimental in .NET 10; it is the supported way to get Fluent styles.
        var mode = settings.Theme?.ToUpperInvariant() switch
        {
            "LIGHT" => ThemeMode.Light,
            "DARK" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
        if (window.ThemeMode != mode)
        {
            window.ThemeMode = mode;
        }
#pragma warning restore WPF0001
    }
}
