using HaloDesk.Core.Input;

namespace HaloDesk.Platform.Windows.Hotkeys;

/// <summary>Registers named global hotkeys and reports presses on the UI thread.</summary>
public interface IHotkeyService
{
    /// <summary>Raised on the UI thread when a registered hotkey is pressed.</summary>
    event EventHandler<HotkeyPressedEventArgs>? Pressed;

    /// <summary>Gets the hotkey registered under <paramref name="name"/>, or <see langword="null"/>.</summary>
    /// <param name="name">Hotkey name, e.g. <c>ring</c>.</param>
    /// <returns>The gesture.</returns>
    HotkeyGesture? GetRegistered(string name);

    /// <summary>Registers <paramref name="gesture"/> under <paramref name="name"/>, replacing that name's previous hotkey. Never throws on conflicts.</summary>
    /// <param name="name">Hotkey name.</param>
    /// <param name="gesture">Hotkey.</param>
    /// <returns><see langword="false"/> if another application owns the hotkey.</returns>
    bool TryRegister(string name, HotkeyGesture gesture);

    /// <summary>Removes the hotkey registered under <paramref name="name"/>, if any.</summary>
    /// <param name="name">Hotkey name.</param>
    void Unregister(string name);

    /// <summary>Removes every registered hotkey.</summary>
    void UnregisterAll();
}

/// <summary>Timing information for a hotkey press, used to measure hotkey-to-visible latency.</summary>
public sealed class HotkeyPressedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="HotkeyPressedEventArgs"/> class.</summary>
    /// <param name="name">Name of the pressed hotkey.</param>
    /// <param name="timestamp"><see cref="System.Diagnostics.Stopwatch"/> timestamp when <c>WM_HOTKEY</c> was handled.</param>
    /// <param name="messageTime">The message's <c>GetMessageTime</c> value (same clock as <see cref="Environment.TickCount"/>).</param>
    public HotkeyPressedEventArgs(string name, long timestamp, int messageTime)
    {
        Name = name;
        Timestamp = timestamp;
        MessageTime = messageTime;
    }

    /// <summary>Gets the name of the pressed hotkey.</summary>
    public string Name { get; }

    /// <summary>Gets the <see cref="System.Diagnostics.Stopwatch"/> timestamp when the message was handled.</summary>
    public long Timestamp { get; }

    /// <summary>Gets the time the input was posted, on the <see cref="Environment.TickCount"/> clock.</summary>
    public int MessageTime { get; }
}
