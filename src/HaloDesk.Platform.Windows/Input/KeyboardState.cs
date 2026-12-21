using Windows.Win32;

namespace HaloDesk.Platform.Windows.Input;

/// <summary>Reads the physical keyboard state (gesture mode watches for the hotkey's release).</summary>
public static class KeyboardState
{
    /// <summary>Gets a value indicating whether a key is held down right now.</summary>
    /// <param name="virtualKey">Win32 virtual-key code.</param>
    /// <returns><see langword="true"/> while it is down.</returns>
    public static bool IsDown(int virtualKey) => PInvoke.GetAsyncKeyState(virtualKey) < 0;
}
