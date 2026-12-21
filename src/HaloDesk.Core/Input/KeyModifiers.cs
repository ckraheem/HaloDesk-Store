namespace HaloDesk.Core.Input;

/// <summary>Keyboard modifiers. Values match the Win32 <c>MOD_*</c> flags used by <c>RegisterHotKey</c>.</summary>
[Flags]
public enum KeyModifiers
{
    /// <summary>No modifier.</summary>
    None = 0,

    /// <summary>Alt.</summary>
    Alt = 0x1,

    /// <summary>Ctrl.</summary>
    Control = 0x2,

    /// <summary>Shift.</summary>
    Shift = 0x4,

    /// <summary>Windows logo key.</summary>
    Windows = 0x8,
}
