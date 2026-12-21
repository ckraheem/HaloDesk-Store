using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;

namespace HaloDesk.Core.Tests.Geometry;

public class RectTests
{
    [Theory]
    [InlineData(10, 20, 110, 70)] // down-right
    [InlineData(110, 70, 10, 20)] // up-left
    [InlineData(110, 20, 10, 70)] // down-left
    [InlineData(10, 70, 110, 20)] // up-right
    public void FromCorners_normalizes_any_drag_direction(int ax, int ay, int bx, int by)
    {
        var rect = Rect.FromCorners(new Point(ax, ay), new Point(bx, by));

        // Both corner pixels are included.
        rect.Should().Be(new Rect(10, 20, 101, 51));
    }

    [Fact]
    public void FromCorners_of_a_click_is_one_pixel()
    {
        Rect.FromCorners(new Point(-5, 7), new Point(-5, 7)).Should().Be(new Rect(-5, 7, 1, 1));
    }

    [Fact]
    public void Contains_treats_right_and_bottom_as_exclusive()
    {
        var rect = new Rect(0, 0, 10, 10);

        rect.Contains(new Point(0, 0)).Should().BeTrue();
        rect.Contains(new Point(9, 9)).Should().BeTrue();
        rect.Contains(new Point(10, 5)).Should().BeFalse();
        rect.Contains(new Point(5, 10)).Should().BeFalse();
        rect.Contains(new Point(-1, 5)).Should().BeFalse();
    }

    [Fact]
    public void Intersect_returns_the_overlap_or_empty()
    {
        var a = new Rect(0, 0, 100, 100);

        a.Intersect(new Rect(50, 60, 100, 100)).Should().Be(new Rect(50, 60, 50, 40));
        a.Intersect(new Rect(100, 0, 10, 10)).IsEmpty.Should().BeTrue(); // touching edges do not overlap
        a.Intersect(new Rect(-10, -10, 5, 5)).Should().Be(Rect.Empty);
    }

    [Fact]
    public void Union_spans_both_and_ignores_empty()
    {
        var left = new Rect(-1920, 120, 1920, 1080);
        var primary = new Rect(0, 0, 2560, 1440);

        left.Union(primary).Should().Be(Rect.FromEdges(-1920, 0, 2560, 1440));
        Rect.Empty.Union(primary).Should().Be(primary);
        primary.Union(Rect.Empty).Should().Be(primary);
    }

    [Fact]
    public void Offset_moves_without_resizing()
    {
        new Rect(10, 20, 30, 40).Offset(-15, 5).Should().Be(new Rect(-5, 25, 30, 40));
    }

    [Fact]
    public void Virtual_screen_covers_monitors_left_of_and_above_the_primary()
    {
        MonitorInfo[] monitors =
        [
            new(new Rect(0, 0, 3840, 2160), new Rect(0, 0, 3840, 2100), 144, true), // 150 %
            new(new Rect(-1920, 300, 1920, 1080), new Rect(-1920, 300, 1920, 1040), 96, false), // 100 %, left
            new(new Rect(0, -1440, 2560, 1440), new Rect(0, -1440, 2560, 1400), 120, false), // 125 %, above
        ];

        MonitorInfo.VirtualScreen(monitors).Should().Be(Rect.FromEdges(-1920, -1440, 3840, 2160));
    }

    [Fact]
    public void ForRegion_picks_the_monitor_showing_most_of_the_region()
    {
        var primary = new MonitorInfo(new Rect(0, 0, 1920, 1080), Rect.Empty, 96, true);
        var right = new MonitorInfo(new Rect(1920, 0, 2560, 1440), Rect.Empty, 144, false);
        MonitorInfo[] monitors = [primary, right];

        MonitorInfo.ForRegion(monitors, new Rect(1800, 100, 400, 100)).Should().Be(right); // 120 px vs 280 px
        MonitorInfo.ForRegion(monitors, new Rect(100, 100, 1, 1)).Should().Be(primary);
        MonitorInfo.ForRegion(monitors, new Rect(-5000, -5000, 10, 10)).Should().Be(primary); // off-screen: first
        right.Scale.Should().Be(1.5);
    }
}
