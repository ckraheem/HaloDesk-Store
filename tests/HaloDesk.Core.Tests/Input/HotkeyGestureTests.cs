using HaloDesk.Core.Input;

namespace HaloDesk.Core.Tests.Input;

public class HotkeyGestureTests
{
    [Fact]
    public void Default_is_ctrl_alt_space()
    {
        HotkeyGesture.Default.Modifiers.Should().Be(KeyModifiers.Alt);
        HotkeyGesture.Default.VirtualKey.Should().Be(0x31);
        HotkeyGesture.Default.ToString().Should().Be("Alt+1");
    }

    [Theory]
    [InlineData("Ctrl+Alt+Space", KeyModifiers.Control | KeyModifiers.Alt, 0x20)]
    [InlineData("ctrl + alt + space", KeyModifiers.Control | KeyModifiers.Alt, 0x20)]
    [InlineData("Control+Shift+H", KeyModifiers.Control | KeyModifiers.Shift, 'H')]
    [InlineData("Win+Shift+F2", KeyModifiers.Windows | KeyModifiers.Shift, 0x71)]
    [InlineData("Alt+F24", KeyModifiers.Alt, 0x87)]
    [InlineData("Ctrl+Alt+7", KeyModifiers.Control | KeyModifiers.Alt, '7')]
    [InlineData("Ctrl+Backtick", KeyModifiers.Control, 0xC0)]
    [InlineData("Shift+Alt+PageDown", KeyModifiers.Shift | KeyModifiers.Alt, 0x22)]
    [InlineData("Ctrl+Alt+PrintScreen", KeyModifiers.Control | KeyModifiers.Alt, 0x2C)]
    public void Parses_valid_hotkeys(string text, KeyModifiers modifiers, int vk)
    {
        HotkeyGesture.TryParse(text, out var gesture).Should().BeTrue();
        gesture!.Modifiers.Should().Be(modifiers);
        gesture.VirtualKey.Should().Be(vk);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Space")] // no modifier
    [InlineData("Ctrl+Alt")] // no key
    [InlineData("Ctrl+A+B")] // two keys
    [InlineData("Ctrl+Ctrl+A")] // duplicate modifier
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Hyper")]
    public void Rejects_invalid_hotkeys(string? text) =>
        HotkeyGesture.TryParse(text, out _).Should().BeFalse();

    [Theory]
    [InlineData("alt+ctrl+space", "Ctrl+Alt+Space")]
    [InlineData("shift+win+f2", "Shift+Win+F2")]
    [InlineData("ctrl+k", "Ctrl+K")]
    public void Round_trips_to_canonical_text(string text, string expected)
    {
        HotkeyGesture.TryParse(text, out var gesture).Should().BeTrue();
        gesture!.ToString().Should().Be(expected);
        HotkeyGesture.TryParse(gesture.ToString(), out var again).Should().BeTrue();
        again.Should().Be(gesture);
    }
}
