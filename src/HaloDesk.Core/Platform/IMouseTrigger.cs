namespace HaloDesk.Core.Platform;

/// <summary>
/// The mouse ways to open the ring, with one low-level hook: holding the middle button (<c>mouseTrigger: "Middle"</c>; a quick
/// middle click or a middle drag still reaches the app) and Alt+Right-click (<c>altRightClick</c>; the context menu does not
/// open). Plain right-clicks are never touched.
/// </summary>
public interface IMouseTrigger
{
    /// <summary>Raised on the UI thread when the middle button has been held long enough to open the ring.</summary>
    event EventHandler<PointerClickEventArgs>? Pressed;

    /// <summary>Raised on the UI thread when the middle button is released after <see cref="Pressed"/> (gesture mode picks a slice then).</summary>
    event EventHandler? Released;

    /// <summary>Raised on the UI thread for an Alt+Right-click the trigger took.</summary>
    event EventHandler<PointerClickEventArgs>? AltRightClicked;

    /// <summary>Gets a value indicating whether the hook is installed.</summary>
    bool IsRunning { get; }

    /// <summary>Gets or sets a value indicating whether holding the middle button opens the ring.</summary>
    bool MiddleButton { get; set; }

    /// <summary>Gets or sets where Alt+Right-click opens the ring.</summary>
    AltRightClickMode AltRightClick { get; set; }

    /// <summary>Installs the low-level mouse hook. Call on the UI thread.</summary>
    /// <returns><see langword="true"/> if the hook is installed.</returns>
    bool Install();

    /// <summary>Removes the hook.</summary>
    void Uninstall();
}

/// <summary>Where Alt+Right-click opens the ring.</summary>
public enum AltRightClickMode
{
    /// <summary>Never: Alt+Right-click reaches the app.</summary>
    Off,

    /// <summary>Over Explorer windows and the Desktop: the ring for the file under the pointer.</summary>
    Explorer,

    /// <summary>Over any window.</summary>
    Everywhere,
}

/// <summary>A mouse click the trigger took.</summary>
/// <param name="x">Screen X in physical pixels.</param>
/// <param name="y">Screen Y in physical pixels.</param>
/// <param name="window">The top-level window under the pointer.</param>
public sealed class PointerClickEventArgs(int x, int y, nint window) : EventArgs
{
    /// <summary>Gets the screen X in physical pixels.</summary>
    public int X { get; } = x;

    /// <summary>Gets the screen Y in physical pixels.</summary>
    public int Y { get; } = y;

    /// <summary>Gets the top-level window under the pointer.</summary>
    public nint Window { get; } = window;
}
