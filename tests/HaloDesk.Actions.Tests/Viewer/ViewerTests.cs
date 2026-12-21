using HaloDesk.Actions.Viewer;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Viewer;

public class ViewerTests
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
}
