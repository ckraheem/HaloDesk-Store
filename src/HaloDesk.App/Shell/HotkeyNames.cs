namespace HaloDesk.App;

/// <summary>Names of HaloDesk's global hotkeys (keys for <see cref="Platform.Windows.Hotkeys.IHotkeyService"/>).</summary>
internal static class HotkeyNames
{
    /// <summary>Opens the context ring (<c>hotkey</c> in settings.json).</summary>
    public const string Ring = "ring";

    /// <summary>Opens the Clipboard ring (<c>clipboardHotkey</c> in settings.json).</summary>
    public const string Clipboard = "clipboard";

    /// <summary>Starts a region screenshot (<c>captureHotkey</c> in settings.json).</summary>
    public const string Capture = "capture";

    /// <summary>The middle-button trigger (<c>mouseTrigger</c> in settings.json); not a registered hotkey.</summary>
    public const string Mouse = "mouse";

    /// <summary>Alt+Right-click (<c>altRightClick</c> in settings.json); not a registered hotkey.</summary>
    public const string AltRight = "altright";
}
