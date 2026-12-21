using System.Runtime.InteropServices;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace HaloDesk.Platform.Windows.Input;

/// <summary>Injects keyboard shortcuts with <c>SendInput</c>.</summary>
public sealed class Win32InputSimulator : IInputSimulator
{
    private static readonly (VIRTUAL_KEY Key, KeyModifiers Modifier)[] PhysicalModifiers =
    [
        (VIRTUAL_KEY.VK_LCONTROL, KeyModifiers.Control),
        (VIRTUAL_KEY.VK_RCONTROL, KeyModifiers.Control),
        (VIRTUAL_KEY.VK_LMENU, KeyModifiers.Alt),
        (VIRTUAL_KEY.VK_RMENU, KeyModifiers.Alt),
        (VIRTUAL_KEY.VK_LSHIFT, KeyModifiers.Shift),
        (VIRTUAL_KEY.VK_RSHIFT, KeyModifiers.Shift),
        (VIRTUAL_KEY.VK_LWIN, KeyModifiers.Windows),
        (VIRTUAL_KEY.VK_RWIN, KeyModifiers.Windows),
    ];

    /// <inheritdoc />
    public bool SendShortcut(KeyModifiers modifiers, int virtualKey)
    {
        var inputs = new List<INPUT>(16);

        // Press the wanted modifiers first so that releasing a held Alt does not activate the target's menu bar.
        foreach (var key in Wanted(modifiers))
        {
            inputs.Add(Key(key, up: false));
        }

        // Release modifiers the user is still holding that are not part of the shortcut.
        foreach (var (key, flag) in PhysicalModifiers)
        {
            if (!modifiers.HasFlag(flag) && PInvoke.GetAsyncKeyState((int)key) < 0)
            {
                inputs.Add(Key(key, up: true));
            }
        }

        inputs.Add(Key((VIRTUAL_KEY)virtualKey, up: false));
        inputs.Add(Key((VIRTUAL_KEY)virtualKey, up: true));

        foreach (var key in Wanted(modifiers).Reverse())
        {
            inputs.Add(Key(key, up: true));
        }

        var span = CollectionsMarshal.AsSpan(inputs);
        return PInvoke.SendInput(span, Marshal.SizeOf<INPUT>()) == span.Length;
    }

    private static IEnumerable<VIRTUAL_KEY> Wanted(KeyModifiers modifiers)
    {
        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            yield return VIRTUAL_KEY.VK_CONTROL;
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            yield return VIRTUAL_KEY.VK_SHIFT;
        }

        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            yield return VIRTUAL_KEY.VK_MENU;
        }

        if (modifiers.HasFlag(KeyModifiers.Windows))
        {
            yield return VIRTUAL_KEY.VK_LWIN;
        }
    }

    private static INPUT Key(VIRTUAL_KEY key, bool up) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT
            {
                wVk = key,
                dwFlags = up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0,
            },
        },
    };
}
