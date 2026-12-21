using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using HaloDesk.Core.Input;

namespace HaloDesk.App.Settings;

/// <summary>
/// Records a hotkey: focus it and press the combination. Backspace or Delete clears it when <see cref="AllowEmpty"/> is set
/// (an empty hotkey turns that feature off). Only combinations that <c>settings.json</c> accepts are taken.
/// While a box has focus HaloDesk's own global hotkeys are paused (<see cref="RecordingChanged"/>), so the current shortcut
/// can be pressed and recorded instead of opening the ring.
/// </summary>
internal sealed class HotkeyBox : TextBox
{
    /// <summary>Identifies <see cref="AllowEmpty"/>.</summary>
    public static readonly DependencyProperty AllowEmptyProperty =
        DependencyProperty.Register(nameof(AllowEmpty), typeof(bool), typeof(HotkeyBox), new PropertyMetadata(false));

    private const string Hint = "Press Ctrl, Alt, Shift or Win plus a key";
    private const int WmSysChar = 0x0106;
    private const int WmSysCommand = 0x0112;
    private const int ScKeyMenu = 0xF100;

    private HwndSource? _source;

    public HotkeyBox()
    {
        SetResourceReference(StyleProperty, typeof(TextBox)); // Use the TextBox look of the current theme (Fluent in Settings).
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        IsUndoEnabled = false;
        ToolTip = Hint;
        Cursor = Cursors.Hand;
    }

    /// <summary>Raised with <see langword="true"/> when a box starts recording (gets keyboard focus) and <see langword="false"/> when it stops.</summary>
    public static event EventHandler<bool>? RecordingChanged;

    /// <summary>Raised with what the recording box has to say: the prompt, the accepted hotkey or why a combination was refused.</summary>
    public static event EventHandler<string>? Feedback;

    /// <summary>Gets or sets a value indicating whether the hotkey may be cleared.</summary>
    public bool AllowEmpty
    {
        get => (bool)GetValue(AllowEmptyProperty);
        set => SetValue(AllowEmptyProperty, value);
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _source = PresentationSource.FromVisual(this) as HwndSource;
        _source?.AddHook(SuppressKeyMenu);
        RecordingChanged?.Invoke(this, true);
        Feedback?.Invoke(this, AllowEmpty
            ? "Recording: press Ctrl, Alt, Shift or Win plus a key (Backspace turns it off). If nothing happens, another app owns that combination."
            : "Recording: press Ctrl, Alt, Shift or Win plus a key. If nothing happens, another app owns that combination.");
        SelectAll();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        _source?.RemoveHook(SuppressKeyMenu);
        _source = null;
        RecordingChanged?.Invoke(this, false);
    }

    /// <summary>
    /// Alt+Space (so also Ctrl+Alt+Space) and a lone Alt open the window's system menu or menu mode, which then swallows every
    /// key: while recording, those keys belong to the box.
    /// </summary>
    private static nint SuppressKeyMenu(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WmSysChar || (msg == WmSysCommand && (wParam & 0xFFF0) == ScKeyMenu))
        {
            handled = true;
        }

        return 0;
    }

    /// <inheritdoc />
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };

        if (key is Key.Tab or Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            return; // Tab still moves focus; Escape is never a hotkey.
        }

        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return; // Wait for the main key.
        }

        if (key is Key.Back or Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (AllowEmpty)
            {
                Text = string.Empty;
                Feedback?.Invoke(this, "Turned off.");
            }
            else
            {
                Feedback?.Invoke(this, "The ring always needs a hotkey: press a new combination instead.");
            }

            return;
        }

        var modifiers = KeyModifiers.None;
        var held = Keyboard.Modifiers;
        if (held.HasFlag(ModifierKeys.Control))
        {
            modifiers |= KeyModifiers.Control;
        }

        if (held.HasFlag(ModifierKeys.Alt))
        {
            modifiers |= KeyModifiers.Alt;
        }

        if (held.HasFlag(ModifierKeys.Shift))
        {
            modifiers |= KeyModifiers.Shift;
        }

        if (held.HasFlag(ModifierKeys.Windows) || Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
        {
            modifiers |= KeyModifiers.Windows;
        }

        var text = new HotkeyGesture(modifiers, KeyInterop.VirtualKeyFromKey(key)).ToString();
        if (HotkeyGesture.TryParse(text, out _))
        {
            Text = text;
            Feedback?.Invoke(this, $"{text} set. Click the box again to change it.");
            Keyboard.ClearFocus(); // Done recording: the global hotkeys come back, including the new one once it is saved.
        }
        else
        {
            Feedback?.Invoke(this, modifiers == KeyModifiers.None
                ? $"{text} alone cannot be a hotkey: hold Ctrl, Alt, Shift or Win with it."
                : $"{text} cannot be used: pick a letter, digit, F1–F24, Space, Enter, an arrow or PrintScreen.");
        }
    }
}
