using HaloDesk.Actions.Builtin;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Builtin;

public class SnippetActionTests
{
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IInputSimulator _input = Substitute.For<IInputSimulator>();

    [Fact]
    public async Task Copy_sets_clipboard_text()
    {
        _clipboard.SetTextAsync("hi", Arg.Any<CancellationToken>()).Returns(true);

        var result = await new SnippetCopyAction(_clipboard).ExecuteAsync(ActionContext.Empty, Text("hi"), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Message.Should().NotContain("hi", "toasts must not echo clipboard contents");
    }

    [Fact]
    public async Task Copy_fails_when_clipboard_is_busy()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new SnippetCopyAction(_clipboard).ExecuteAsync(ActionContext.Empty, Text("hi"), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task Paste_sets_clipboard_then_sends_ctrl_v()
    {
        _clipboard.SetTextAsync("snippet", Arg.Any<CancellationToken>()).Returns(true);
        _input.SendShortcut(KeyModifiers.Control, 'V').Returns(true);

        var result = await new SnippetPasteAction(_clipboard, _input).ExecuteAsync(ActionContext.Empty, Text("snippet"), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        Received.InOrder(() =>
        {
            _clipboard.SetTextAsync("snippet", Arg.Any<CancellationToken>());
            _input.SendShortcut(KeyModifiers.Control, 'V');
        });
    }

    [Fact]
    public async Task Paste_does_not_send_keys_when_clipboard_fails()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new SnippetPasteAction(_clipboard, _input).ExecuteAsync(ActionContext.Empty, Text("x"), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        _input.DidNotReceiveWithAnyArgs().SendShortcut(default, default);
    }

    [Fact]
    public async Task Paste_reports_blocked_keystroke()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _input.SendShortcut(Arg.Any<KeyModifiers>(), Arg.Any<int>()).Returns(false);

        var result = await new SnippetPasteAction(_clipboard, _input).ExecuteAsync(ActionContext.Empty, Text("x"), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Ctrl+V");
    }

    [Fact]
    public async Task Missing_text_fails_without_side_effects()
    {
        var copy = await new SnippetCopyAction(_clipboard).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var paste = await new SnippetPasteAction(_clipboard, _input).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        copy.Success.Should().BeFalse();
        paste.Success.Should().BeFalse();
        await _clipboard.DidNotReceiveWithAnyArgs().SetTextAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Clipboard_exception_becomes_failure_result()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns<bool>(_ => throw new InvalidOperationException("locked"));

        var result = await new SnippetPasteAction(_clipboard, _input).ExecuteAsync(ActionContext.Empty, Text("x"), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
    }

    private static Dictionary<string, string> Text(string text) => new() { ["text"] = text };
}
