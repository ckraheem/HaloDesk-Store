using HaloDesk.Core.Input;

namespace HaloDesk.Core.Platform;

/// <summary>Sends synthetic keyboard input to the foreground window.</summary>
public interface IInputSimulator
{
    /// <summary>
    /// Sends a shortcut such as Ctrl+V. Modifiers the user is still physically holding are released first
    /// so they do not combine with the shortcut.
    /// </summary>
    /// <param name="modifiers">Modifiers to hold.</param>
    /// <param name="virtualKey">Win32 virtual-key code of the main key.</param>
    /// <returns><see langword="true"/> if every input event was injected.</returns>
    bool SendShortcut(KeyModifiers modifiers, int virtualKey);
}
