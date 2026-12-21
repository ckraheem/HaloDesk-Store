using HaloDesk.Core.Geometry;

namespace HaloDesk.Core.Tests.Geometry;

public class RadialHitTestTests
{
    [Theory]
    [InlineData(0, -100, 0)] // 12 o'clock
    [InlineData(70, -70, 1)] // 1:30
    [InlineData(100, 0, 2)] // 3 o'clock
    [InlineData(0, 100, 4)] // 6 o'clock
    [InlineData(-100, 0, 6)] // 9 o'clock
    [InlineData(-70, -70, 7)] // 10:30
    public void Eight_slices_go_clockwise_from_12_oclock(double dx, double dy, int expected) =>
        RadialHitTest.SliceAt(dx, dy, 8, 30).Should().Be(expected);

    [Fact]
    public void Boundaries_split_halfway_between_slice_centers()
    {
        static (double, double) At(double degrees) => (100 * Math.Sin(degrees * Math.PI / 180), -100 * Math.Cos(degrees * Math.PI / 180));

        var (x1, y1) = At(22.4);
        var (x2, y2) = At(22.6);
        var (x3, y3) = At(-22.4);
        RadialHitTest.SliceAt(x1, y1, 8, 30).Should().Be(0);
        RadialHitTest.SliceAt(x2, y2, 8, 30).Should().Be(1);
        RadialHitTest.SliceAt(x3, y3, 8, 30).Should().Be(0); // just left of 12 o'clock is still slice 1
    }

    [Fact]
    public void Dead_zone_and_empty_rings_pick_nothing()
    {
        RadialHitTest.SliceAt(10, 10, 8, 40).Should().BeNull();
        RadialHitTest.SliceAt(100, 0, 0, 40).Should().BeNull();
    }

    [Theory]
    [InlineData(1, 100, 0, 0)]
    [InlineData(3, 100, 10, 1)] // 3 slices: 120° each, slice 2 centered at 4 o'clock
    [InlineData(3, -100, 10, 2)]
    public void Other_slice_counts(int count, double dx, double dy, int expected) =>
        RadialHitTest.SliceAt(dx, dy, count, 30).Should().Be(expected);
}
