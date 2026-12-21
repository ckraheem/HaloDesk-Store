using HaloDesk.Actions.Windowing;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Windowing;

public class WindowActionTests
{
    private const nint Hwnd = 0x1234;
    private static readonly Rect Work = new(0, 0, 1920, 1040);
    private static readonly ActionContext Context = ActionContext.Empty with { ForegroundHwnd = Hwnd };

    private readonly IWindowManager _windows = Substitute.For<IWindowManager>();
    private readonly IScreenCapture _screen = Substitute.For<IScreenCapture>();

    public WindowActionTests()
    {
        _windows.GetWindow(Hwnd).Returns(Window());
        _windows.SetBounds(default, default, default).ReturnsForAnyArgs(WindowOpResult.Ok);
        _windows.SetTopmost(default, default).ReturnsForAnyArgs(WindowOpResult.Ok);
        _windows.ToggleMaximize(default).ReturnsForAnyArgs(WindowOpResult.Ok);
    }

    [Theory]
    [InlineData("left", 0, 0, 960, 1040)]
    [InlineData("right", 960, 0, 960, 1040)]
    [InlineData("top", 0, 0, 1920, 520)]
    [InlineData("bottom", 0, 520, 1920, 520)]
    [InlineData("center", 288, 156, 1344, 728)]
    public async Task Snap_moves_the_window_within_its_monitor(string position, int left, int top, int width, int height)
    {
        var result = await Run(new WindowSnapAction(_windows), ("position", position));

        result.Success.Should().BeTrue();
        _windows.Received(1).SetBounds(Hwnd, new Rect(left, top, width, height), false);
    }

    [Fact]
    public async Task Unknown_position_fails_without_touching_the_window()
    {
        var result = await Run(new WindowSnapAction(_windows), ("position", "diagonal"));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("diagonal");
        _windows.DidNotReceiveWithAnyArgs().SetBounds(default, default, default);
    }

    [Fact]
    public async Task Elevated_windows_fail_with_a_clear_message()
    {
        _windows.SetBounds(default, default, default).ReturnsForAnyArgs(WindowOpResult.AccessDenied);

        var result = await Run(new WindowSnapAction(_windows), ("position", "left"));

        result.Success.Should().BeFalse();
        result.Message.Should().Be(WindowAction.ElevatedMessage);
    }

    [Fact]
    public async Task No_manageable_window_fails_gracefully()
    {
        _windows.GetWindow(Hwnd).Returns((ManagedWindow?)null);

        var result = await Run(new WindowTopmostAction(_windows));

        result.Success.Should().BeFalse();
        result.Message.Should().Be(WindowAction.NoWindowMessage);
        new WindowTopmostAction(_windows).CanExecute(ActionContext.Empty).Should().BeFalse();
    }

    [Fact]
    public async Task Exceptions_become_failed_results()
    {
        _windows.GetWindow(Hwnd).Returns(_ => throw new InvalidOperationException("boom"));

        var result = await Run(new WindowMaximizeAction(_windows));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("boom");
    }

    [Fact]
    public async Task Next_monitor_scales_the_window_and_keeps_it_maximized()
    {
        _windows.GetWindow(Hwnd).Returns(Window(new Rect(0, 0, 960, 520), maximized: true));
        _screen.GetMonitors().Returns(
        [
            new MonitorInfo(new Rect(0, 0, 1920, 1080), Work, 96, true),
            new MonitorInfo(new Rect(1920, 0, 3840, 2160), new Rect(1920, 0, 3840, 2080), 192, false),
        ]);

        var result = await Run(new WindowNextMonitorAction(_windows, _screen));

        result.Success.Should().BeTrue();
        _windows.Received(1).SetBounds(Hwnd, new Rect(1920, 0, 1920, 1040), true);
    }

    [Fact]
    public async Task Next_monitor_with_one_monitor_says_so()
    {
        _screen.GetMonitors().Returns([new MonitorInfo(new Rect(0, 0, 1920, 1080), Work, 96, true)]);

        var result = await Run(new WindowNextMonitorAction(_windows, _screen));

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("one monitor");
    }

    [Fact]
    public async Task Topmost_toggles_and_reports_the_new_state()
    {
        (await Run(new WindowTopmostAction(_windows))).Message.Should().Be("Always on top: on");
        _windows.Received(1).SetTopmost(Hwnd, true);

        _windows.GetWindow(Hwnd).Returns(Window(topmost: true));
        (await Run(new WindowTopmostAction(_windows))).Message.Should().Be("Always on top: off");
        _windows.Received(1).SetTopmost(Hwnd, false);
    }

    [Fact]
    public async Task Maximize_toggles_and_reports_the_new_state()
    {
        (await Run(new WindowMaximizeAction(_windows))).Message.Should().Be("Maximized");

        _windows.GetWindow(Hwnd).Returns(Window(maximized: true));
        (await Run(new WindowMaximizeAction(_windows))).Message.Should().Be("Restored");
        _windows.Received(2).ToggleMaximize(Hwnd);
    }

    [Theory]
    [InlineData(0, "No other windows to minimize")]
    [InlineData(1, "Minimized 1 window")]
    [InlineData(7, "Minimized 7 windows")]
    public async Task Minimize_others_reports_the_count(int count, string message)
    {
        _windows.MinimizeAllExcept(Hwnd).Returns(count);

        (await Run(new WindowMinimizeOthersAction(_windows))).Message.Should().Be(message);
    }

    [Fact]
    public void Nothing_needs_confirmation()
    {
        IRadialAction[] actions =
        [
            new WindowSnapAction(_windows), new WindowNextMonitorAction(_windows, _screen), new WindowTopmostAction(_windows),
            new WindowMaximizeAction(_windows), new WindowMinimizeOthersAction(_windows),
        ];

        actions.Should().OnlyContain(a => !a.RequiresConfirmation && a.CanExecute(Context));
        actions.Select(a => a.Id).Should().OnlyHaveUniqueItems().And.OnlyContain(id => id.StartsWith("window.", StringComparison.Ordinal));
    }

    private static ManagedWindow Window(Rect? bounds = null, bool maximized = false, bool topmost = false) =>
        new(Hwnd, bounds ?? new Rect(100, 100, 800, 600), Work, maximized, topmost);

    private static Task<ActionResult> Run(IRadialAction action, params (string Key, string Value)[] args) =>
        action.ExecuteAsync(Context, args.ToDictionary(a => a.Key, a => a.Value), TestContext.Current.CancellationToken);
}
