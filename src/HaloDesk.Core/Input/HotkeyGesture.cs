using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace HaloDesk.Core.Input;

/// <summary>A global hotkey such as <c>Ctrl+Alt+Space</c>: modifiers plus one Win32 virtual-key code.</summary>
/// <param name="Modifiers">Required modifiers (at least one).</param>
/// <param name="VirtualKey">Win32 virtual-key code of the main key.</param>
public sealed record HotkeyGesture(KeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>The default hotkey, <c>Alt+1</c>.</summary>
    public static readonly HotkeyGesture Default = new(KeyModifiers.Alt, 0x31);

    private static readonly Dictionary<string, int> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Space"] = 0x20,
        ["Enter"] = 0x0D,
        ["Tab"] = 0x09,
        ["Insert"] = 0x2D,
        ["Delete"] = 0x2E,
        ["Home"] = 0x24,
        ["End"] = 0x23,
        ["PageUp"] = 0x21,
        ["PageDown"] = 0x22,
        ["Left"] = 0x25,
        ["Up"] = 0x26,
        ["Right"] = 0x27,
        ["Down"] = 0x28,
        ["Backtick"] = 0xC0,
        ["PrintScreen"] = 0x2C,
    };

    /// <summary>Parses text such as <c>Ctrl+Alt+Space</c> or <c>Win+Shift+F2</c>.</summary>
    /// <param name="text">Hotkey text. Tokens are separated by <c>+</c> and are case-insensitive.</param>
    /// <param name="gesture">The parsed gesture.</param>
    /// <returns><see langword="true"/> if the text is a valid hotkey with at least one modifier and exactly one key.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out HotkeyGesture? gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = KeyModifiers.None;
        int? key = null;
        foreach (var raw in text.Split('+'))
        {
            var token = raw.Trim();
            var modifier = ParseModifier(token);
            if (modifier != KeyModifiers.None)
            {
                if (modifiers.HasFlag(modifier))
                {
                    return false;
                }

                modifiers |= modifier;
                continue;
            }

            if (key is not null || !TryParseKey(token, out var vk))
            {
                return false;
            }

            key = vk;
        }

        if (modifiers == KeyModifiers.None || key is null)
        {
            return false;
        }

        gesture = new HotkeyGesture(modifiers, key.Value);
        return true;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Modifiers.HasFlag(KeyModifiers.Control))
        {
            sb.Append("Ctrl+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Alt))
        {
            sb.Append("Alt+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Shift))
        {
            sb.Append("Shift+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Windows))
        {
            sb.Append("Win+");
        }

        sb.Append(KeyName(VirtualKey));
        return sb.ToString();
    }

    private static KeyModifiers ParseModifier(string token) => token.ToUpperInvariant() switch
    {
        "CTRL" or "CONTROL" => KeyModifiers.Control,
        "ALT" => KeyModifiers.Alt,
        "SHIFT" => KeyModifiers.Shift,
        "WIN" or "WINDOWS" => KeyModifiers.Windows,
        _ => KeyModifiers.None,
    };

    private static bool TryParseKey(string token, out int vk)
    {
        vk = 0;
        if (token.Length == 1 && char.IsAsciiLetterOrDigit(token[0]))
        {
            vk = char.ToUpperInvariant(token[0]);
            return true;
        }

        if (token.Length is 2 or 3 && (token[0] is 'F' or 'f')
            && int.TryParse(token.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 24)
        {
            vk = 0x70 + n - 1;
            return true;
        }

        return NamedKeys.TryGetValue(token, out vk);
    }

    private static string KeyName(int vk)
    {
        if (vk is >= '0' and <= '9' or >= 'A' and <= 'Z')
        {
            return ((char)vk).ToString();
        }

        if (vk is >= 0x70 and <= 0x87)
        {
            return "F" + (vk - 0x70 + 1).ToString(CultureInfo.InvariantCulture);
        }

        foreach (var (name, code) in NamedKeys)
        {
            if (code == vk)
            {
                return name;
            }
        }

        return "0x" + vk.ToString("X2", CultureInfo.InvariantCulture);
    }
}
