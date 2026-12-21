using HaloDesk.Actions.Ai;
using HaloDesk.Actions.Viewer;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Viewer;

public class ViewerAndAiTests
{
    // view.content picks the right content

    [Fact]
    public void Plain_text_with_copied_html_shows_the_html()
    {
        var content = ViewContentAction.Choose("Clipboard", "Hello world", "<p>Hello <b>world</b></p>", ContentKind.Auto)!;

        content.Kind.Should().Be(ContentKind.Html);
        content.Text.Should().Be("<p>Hello <b>world</b></p>");
    }

    [Fact]
    public void Json_text_wins_over_copied_html()
    {
        var content = ViewContentAction.Choose("Clipboard", "{\"a\":1}", "<pre>{\"a\":1}</pre>", ContentKind.Auto)!;

        content.Text.Should().Be("{\"a\":1}");
        content.Kind.Should().Be(ContentKind.Auto);
    }

    [Fact]
    public void Asking_for_html_uses_html_text_first_then_the_html_format()
    {
        ViewContentAction.Choose("t", "<div>x</div>", "<p>y</p>", ContentKind.Html)!.Text.Should().Be("<div>x</div>");
        ViewContentAction.Choose("t", "plain", "<p>y</p>", ContentKind.Html)!.Text.Should().Be("<p>y</p>");
        ViewContentAction.Choose("t", null, null, ContentKind.Auto).Should().BeNull();
    }

    [Fact]
    public async Task View_action_reports_viewer_errors()
    {
        var clipboard = Substitute.For<IClipboardService>();
        var viewer = Substitute.For<IContentViewer>();
        clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("{}");
        viewer.ShowAsync(Arg.Any<ViewerContent>(), Arg.Any<CancellationToken>()).Returns("The viewer needs the WebView2 Runtime.");

        var result = await new ViewContentAction(clipboard, Substitute.For<IInputSimulator>(), viewer)
            .ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("WebView2");
    }

    // ai.ask

    private readonly IConfigStore _config = Substitute.For<IConfigStore>();
    private readonly ISecretStore _secrets = Substitute.For<ISecretStore>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IInputSimulator _input = Substitute.For<IInputSimulator>();

    private AskAiAction Ai() => new(_config, _secrets, _clipboard, _input, Substitute.For<IToastService>(), NullLogger<AskAiAction>.Instance);

    [Fact]
    public void Ai_asks_once_per_endpoint()
    {
        var args = new Dictionary<string, string>();
        _config.Settings.Returns(AppSettings.Default with { AiEndpoint = "https://api.example.com/v1", AiModel = "m" });
        Ai().NeedsConfirmation(args).Should().BeTrue();
        Ai().Describe(ActionContext.Empty, args).Title.Should().Contain("api.example.com");

        _config.Settings.Returns(AppSettings.Default with { AiEndpoint = "https://api.example.com/v1", AiAcceptedEndpoint = "https://api.example.com/v1" });
        Ai().NeedsConfirmation(args).Should().BeFalse();

        _config.Settings.Returns(AppSettings.Default with { AiEndpoint = "https://other.example.com/v1", AiAcceptedEndpoint = "https://api.example.com/v1" });
        Ai().NeedsConfirmation(args).Should().BeTrue();

        Ai().RequiresConfirmation.Should().BeTrue(); // the conservative answer when arguments are unknown
    }

    [Fact]
    public async Task Ai_without_setup_sends_nothing()
    {
        _config.Settings.Returns(AppSettings.Default with { AiEndpoint = "https://api.example.com/v1", AiModel = "m" });
        _secrets.Read(AskAiAction.KeyName).Returns((string?)null);

        var result = await Ai().ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Settings");
        _input.DidNotReceiveWithAnyArgs().SendShortcut(default, default);
        _config.DidNotReceiveWithAnyArgs().SaveSettings(default!);
    }

    [Fact]
    public async Task Ai_rejects_unknown_prompts_before_copying()
    {
        _config.Settings.Returns(AppSettings.Default with { AiEndpoint = "https://api.example.com/v1", AiModel = "m" });
        _secrets.Read(AskAiAction.KeyName).Returns("k");

        var result = await Ai().ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["prompt"] = "poem" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("poem");
        _input.DidNotReceiveWithAnyArgs().SendShortcut(default, default);
    }
}
