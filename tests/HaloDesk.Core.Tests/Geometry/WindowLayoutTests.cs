using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;

namespace HaloDesk.Core.Tests.Geometry;

public class WindowLayoutTests
{
    private static readonly Rect Work = new(0, 0, 1921, 1041); // odd sizes on purpose

    [Theory]
    [InlineData(SnapPosition.Left, 0, 0, 960, 1041)]
    [InlineData(SnapPosition.Right, 960, 0, 961, 1041)]
    [InlineData(SnapPosition.Top, 0, 0, 1921, 520)]
    [InlineData(SnapPosition.Bottom, 0, 520, 1921, 521)]
    public void Halves_cover_the_work_area_without_gaps(SnapPosition position, int left, int top, int width, int height) =>
        WindowLayout.Snap(Work, position).Should().Be(new Rect(left, top, width, height));

    [Fact]
    public void Center_is_70_percent_and_centered_on_a_secondary_monitor()
    {
        var work = new Rect(-2560, 100, 2560, 1400);

        WindowLayout.Snap(work, SnapPosition.Center).Should().Be(new Rect(-2560 + 384, 100 + 210, 1792, 980));
    }

    [Theory]
    [InlineData("left", SnapPosition.Left)]
    [InlineData(" CENTER ", SnapPosition.Center)]
    [InlineData("Bottom", SnapPosition.Bottom)]
    public void Positions_parse_case_insensitively(string text, SnapPosition expected)
    {
        WindowLayout.TryParse(text, out var position).Should().BeTrue();
        position.Should().Be(expected);
    }

    [Theory]
    [InlineData("middle")]
    [InlineData("2")]
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_positions_are_rejected(string? text) => WindowLayout.TryParse(text, out _).Should().BeFalse();

    [Fact]
    public void Next_monitor_goes_left_to_right_and_wraps()
    {
        var left = Monitor(-1920, 0, 1920, 1080);
        var primary = Monitor(0, 0, 2560, 1440, primary: true);
        var right = Monitor(2560, 200, 1920, 1080);
        MonitorInfo[] monitors = [primary, right, left]; // enumeration order does not matter

        WindowLayout.NextMonitor(monitors, new Rect(-1000, 100, 800, 600)).Should().Be(primary);
        WindowLayout.NextMonitor(monitors, new Rect(100, 100, 800, 600)).Should().Be(right);
        WindowLayout.NextMonitor(monitors, new Rect(3000, 300, 800, 600)).Should().Be(left);
        WindowLayout.NextMonitor([primary], new Rect(100, 100, 800, 600)).Should().BeNull();
    }

    [Fact]
    public void Moving_keeps_relative_position_and_size()
    {
        var from = new Rect(0, 0, 1920, 1040);
        var to = new Rect(1920, 0, 3840, 2080);

        // Left third, top half -> left third, top half of a monitor twice as big.
        WindowLayout.MoveProportional(new Rect(0, 0, 640, 520), from, to).Should().Be(new Rect(1920, 0, 1280, 1040));
        WindowLayout.MoveProportional(new Rect(960, 520, 480, 260), from, to).Should().Be(new Rect(3840, 1040, 960, 520));
    }

    [Fact]
    public void Moving_clamps_into_the_target_work_area()
    {
        var from = new Rect(0, 0, 1000, 1000);
        var to = new Rect(-800, 0, 800, 600);

        // A window hanging off the right edge comes back inside the target.
        var moved = WindowLayout.MoveProportional(new Rect(900, 900, 400, 400), from, to);

        moved.Right.Should().BeLessThanOrEqualTo(to.Right);
        moved.Bottom.Should().BeLessThanOrEqualTo(to.Bottom);
        moved.Left.Should().BeGreaterThanOrEqualTo(to.Left);
        moved.Width.Should().Be(320);
    }

    private static MonitorInfo Monitor(int left, int top, int width, int height, bool primary = false) =>
        new(new Rect(left, top, width, height), new Rect(left, top, width, height - 40), 96, primary);
}
