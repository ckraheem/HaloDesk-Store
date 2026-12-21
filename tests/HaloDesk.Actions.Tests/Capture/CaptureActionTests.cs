using HaloDesk.Actions.Capture;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Capture;

public class CaptureActionTests
{
    private readonly IScreenCapture _screen = Substitute.For<IScreenCapture>();
    private readonly SnapService _snap;

    public CaptureActionTests()
    {
        var services = new SnapServices(
            _screen,
            Substitute.For<IWindowService>(),
            Substitute.For<IToastService>(),
            Substitute.For<IConfigStore>(),
            Substitute.For<IShellService>(),
            Substitute.For<IProcessLauncher>(),
            NullLoggerFactory.Instance);
        _snap = new SnapService(services, NullLogger<SnapService>.Instance);
    }

    [Fact]
    public void Ids_are_stable_and_nothing_needs_confirmation()
    {
        IRadialAction[] actions = [new CaptureRegionAction(_snap), new CaptureScreenAction(_snap), new CaptureWindowAction(_snap), new CaptureTextAction(_snap), new CaptureColorAction(_snap)];

        actions.Select(a => a.Id).Should().Equal("capture.region", "capture.screen", "capture.window", "capture.text", "capture.color");
        actions.Should().OnlyContain(a => !a.RequiresConfirmation && a.CanExecute(ActionContext.Empty));
    }

    [Fact]
    public async Task Unknown_screen_scope_fails_without_capturing()
    {
        var result = await new CaptureScreenAction(_snap).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["scope"] = "half" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("scope");
        _screen.DidNotReceiveWithAnyArgs().Capture(default);
    }

    [Fact]
    public async Task Unknown_color_format_fails_without_capturing()
    {
        var result = await new CaptureColorAction(_snap).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["format"] = "cmyk" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("format");
        _screen.DidNotReceiveWithAnyArgs().Capture(default);
    }

    [Fact]
    public async Task Window_capture_without_a_window_fails_gracefully()
    {
        var result = await new CaptureWindowAction(_snap).ExecuteAsync(ActionContext.Empty, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("window");
    }

    [Fact]
    public async Task Minimized_window_fails_with_a_message_instead_of_throwing()
    {
        _screen.GetMonitors().Returns([new MonitorInfo(new Core.Geometry.Rect(0, 0, 1920, 1080), new Core.Geometry.Rect(0, 0, 1920, 1040), 96, true)]);
        _screen.GetWindowBounds(42).Returns((Core.Geometry.Rect?)null);
        var context = ActionContext.Empty with { ForegroundHwnd = 42 };

        var result = await new CaptureWindowAction(_snap).ExecuteAsync(context, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("minimized");
    }
}
