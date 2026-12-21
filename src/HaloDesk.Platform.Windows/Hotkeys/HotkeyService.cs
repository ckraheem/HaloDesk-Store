using System.Diagnostics;
using System.Runtime.InteropServices;
using HaloDesk.Core.Input;
using HaloDesk.Platform.Windows.Interop;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace HaloDesk.Platform.Windows.Hotkeys;

/// <summary>Registers named global hotkeys with <c>RegisterHotKey</c> on the shared <see cref="MessageWindow"/>.</summary>
public sealed partial class HotkeyService : IHotkeyService, IDisposable
{
    private const int FirstId = 0x4D1;

    private readonly MessageWindow _window;
    private readonly ILogger<HotkeyService> _logger;
    private readonly Dictionary<string, (int Id, HotkeyGesture Gesture)> _registered = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _ids = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new instance of the <see cref="HotkeyService"/> class.</summary>
    /// <param name="window">Message window that receives <c>WM_HOTKEY</c>.</param>
    /// <param name="logger">Logger.</param>
    public HotkeyService(MessageWindow window, ILogger<HotkeyService> logger)
    {
        _window = window;
        _logger = logger;
        _window.Message += OnMessage;
    }

    /// <inheritdoc />
    public event EventHandler<HotkeyPressedEventArgs>? Pressed;

    /// <inheritdoc />
    public HotkeyGesture? GetRegistered(string name) => _registered.TryGetValue(name, out var entry) ? entry.Gesture : null;

    /// <inheritdoc />
    public bool TryRegister(string name, HotkeyGesture gesture)
    {
        ArgumentNullException.ThrowIfNull(gesture);
        Unregister(name);

        if (!_ids.TryGetValue(name, out var id))
        {
            id = FirstId + _ids.Count;
            _ids[name] = id;
        }

        var modifiers = (HOT_KEY_MODIFIERS)gesture.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (!PInvoke.RegisterHotKey((HWND)_window.Handle, id, modifiers, (uint)gesture.VirtualKey))
        {
            LogRegisterFailed(_logger, name, gesture, Marshal.GetLastPInvokeError());
            return false;
        }

        _registered[name] = (id, gesture);
        LogRegistered(_logger, name, gesture);
        return true;
    }

    /// <inheritdoc />
    public void Unregister(string name)
    {
        if (_registered.Remove(name, out var entry))
        {
            PInvoke.UnregisterHotKey((HWND)_window.Handle, entry.Id);
        }
    }

    /// <inheritdoc />
    public void UnregisterAll()
    {
        foreach (var name in _registered.Keys.ToList())
        {
            Unregister(name);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _window.Message -= OnMessage;
        UnregisterAll();
    }

    private bool OnMessage(uint msg, nuint wParam, nint lParam)
    {
        if (msg != PInvoke.WM_HOTKEY)
        {
            return false;
        }

        var name = _registered.FirstOrDefault(r => (nuint)r.Value.Id == wParam).Key;
        if (name is null)
        {
            return false;
        }

        var args = new HotkeyPressedEventArgs(name, Stopwatch.GetTimestamp(), PInvoke.GetMessageTime());
        try
        {
            Pressed?.Invoke(this, args);
        }
#pragma warning disable CA1031 // A failing subscriber must not break the message loop.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogHandlerFailed(_logger, ex);
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Global hotkey {Name} = {Hotkey} registered")]
    private static partial void LogRegistered(ILogger logger, string name, HotkeyGesture hotkey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not register global hotkey {Name} = {Hotkey} (Win32 error {Error}); it is probably used by another app")]
    private static partial void LogRegisterFailed(ILogger logger, string name, HotkeyGesture hotkey, int error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Hotkey handler failed")]
    private static partial void LogHandlerFailed(ILogger logger, Exception ex);
}
