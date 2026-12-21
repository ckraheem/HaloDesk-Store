using HaloDesk.Actions.Clipboard;
using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Clipboard;

public class TextTransformActionTests
{
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IInputSimulator _input = Substitute.For<IInputSimulator>();

    private TextTransformAction Action(ITextTransform transform) => new(transform, _clipboard, _input);

    [Fact]
    public async Task Transforms_clipboard_text_then_pastes()
    {
        _clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("hello");
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _input.SendShortcut(KeyModifiers.Control, 'V').Returns(true);

        var result = await Action(new UpperCaseTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        Received.InOrder(() =>
        {
            _clipboard.SetTextAsync("HELLO", Arg.Any<CancellationToken>());
            _input.SendShortcut(KeyModifiers.Control, 'V');
        });
    }

    [Fact]
    public async Task Paste_false_only_replaces_the_clipboard()
    {
        _clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("x");
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await Action(new Base64EncodeTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["paste"] = "false" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        _input.DidNotReceiveWithAnyArgs().SendShortcut(default, default);
    }

    [Fact]
    public async Task Invalid_input_fails_and_leaves_the_clipboard_alone()
    {
        _clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("{ not json");

        var result = await Action(new FormatJsonTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("JSON");
        await _clipboard.DidNotReceiveWithAnyArgs().SetTextAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Clipboard_without_text_fails()
    {
        _clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns((string?)null);

        var result = await Action(new LowerCaseTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task Generator_does_not_read_the_clipboard()
    {
        _clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _input.SendShortcut(Arg.Any<KeyModifiers>(), Arg.Any<int>()).Returns(true);

        var result = await Action(new NewGuidTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await _clipboard.DidNotReceiveWithAnyArgs().GetTextAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Clipboard_exception_becomes_a_failure()
    {
        _clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns<string?>(_ => throw new InvalidOperationException("boom"));

        var result = await Action(new UpperCaseTransform()).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
    }
}
