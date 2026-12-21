using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Tests.Geometry;

public class OverlayPlacementTests
{
    private static readonly Rect PrimaryWorkArea = new(0, 0, 1920, 1040);

    [Fact]
    public void Centers_on_cursor_when_there_is_room()
    {
        var rect = OverlayPlacement.CenterOnCursor(new Point(960, 500), 340, 340, PrimaryWorkArea);

        rect.Should().Be(new Rect(790, 330, 340, 340));
    }

    [Theory]
    [InlineData(5, 5, 0, 0)] // top-left corner
    [InlineData(1915, 5, 1580, 0)] // top-right corner
    [InlineData(5, 1035, 0, 700)] // bottom-left corner (taskbar excluded from work area)
    [InlineData(1915, 1035, 1580, 700)] // bottom-right corner
    public void Clamps_to_work_area_edges(int x, int y, int expectedLeft, int expectedTop)
    {
        var rect = OverlayPlacement.CenterOnCursor(new Point(x, y), 340, 340, PrimaryWorkArea);

        rect.Left.Should().Be(expectedLeft);
        rect.Top.Should().Be(expectedTop);
        rect.Right.Should().BeLessThanOrEqualTo(PrimaryWorkArea.Right);
        rect.Bottom.Should().BeLessThanOrEqualTo(PrimaryWorkArea.Bottom);
    }

    [Fact]
    public void Clamps_on_secondary_monitor_with_negative_coordinates()
    {
        // A 150 % monitor to the left of the primary one.
        var left = new Rect(-2560, 0, 2560, 1400);

        var rect = OverlayPlacement.CenterOnCursor(new Point(-2550, 700), 510, 510, left);

        rect.Should().Be(new Rect(-2560, 445, 510, 510));
    }

    [Fact]
    public void Aligns_to_top_left_when_box_is_larger_than_work_area()
    {
        var tiny = new Rect(100, 100, 200, 200);

        var rect = OverlayPlacement.CenterOnCursor(new Point(200, 200), 340, 340, tiny);

        rect.Left.Should().Be(100);
        rect.Top.Should().Be(100);
    }

    [Theory]
    [InlineData(340, 96u, 340)]
    [InlineData(340, 144u, 510)]
    [InlineData(340, 192u, 680)]
    [InlineData(340, 120u, 425)]
    [InlineData(340, 0u, 340)]
    public void Converts_dips_to_pixels(double dips, uint dpi, int expected) =>
        OverlayPlacement.DipsToPixels(dips, dpi).Should().Be(expected);
}
