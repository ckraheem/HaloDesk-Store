using Microsoft.Win32;

namespace HaloDesk.Platform.Windows.Theming;

/// <summary>Reads the Windows app theme (light or dark).</summary>
public static class SystemTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Gets a value indicating whether Windows apps use the light theme. Defaults to light if the setting is missing.</summary>
    /// <returns><see langword="true"/> for light, <see langword="false"/> for dark.</returns>
    public static bool AppsUseLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
    }
}
