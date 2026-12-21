using HaloDesk.Core.Geometry;
using HaloDesk.Core.Imaging;

namespace HaloDesk.Core.Tests.Imaging;

public class PixelationTests
{
    [Fact]
    public void Crop_copies_the_region_and_clips_to_the_image()
    {
        var image = Gradient(10, 10);

        var crop = image.Crop(new Rect(8, 7, 5, 5))!;

        crop.Width.Should().Be(2);
        crop.Height.Should().Be(3);
        crop.GetPixel(0, 0).Should().Be(image.GetPixel(8, 7));
        crop.GetPixel(1, 2).Should().Be(image.GetPixel(9, 9));
        image.Crop(new Rect(20, 20, 5, 5)).Should().BeNull();
    }

    [Fact]
    public void Each_block_becomes_its_average_color()
    {
        var image = PixelBuffer.Create(4, 2);
        // Left 2x2 block: two black and two white pixels -> mid gray. Right block: all red.
        image.SetPixel(0, 0, 0xFF000000);
        image.SetPixel(1, 0, 0xFFFFFFFF);
        image.SetPixel(0, 1, 0xFFFFFFFF);
        image.SetPixel(1, 1, 0xFF000000);
        for (var x = 2; x < 4; x++)
        {
            image.SetPixel(x, 0, 0xFFFF0000);
            image.SetPixel(x, 1, 0xFFFF0000);
        }

        var patch = Pixelation.Pixelate(image, image.Bounds, blockSize: 2)!;

        for (var y = 0; y < 2; y++)
        {
            patch.GetPixel(0, y).Should().Be(0xFF808080);
            patch.GetPixel(1, y).Should().Be(0xFF808080);
            patch.GetPixel(2, y).Should().Be(0xFFFF0000);
            patch.GetPixel(3, y).Should().Be(0xFFFF0000);
        }
    }

    [Fact]
    public void Edge_blocks_are_smaller_and_averaged_on_their_own()
    {
        var image = Gradient(5, 1);

        var patch = Pixelation.Pixelate(image, image.Bounds, blockSize: 4)!;

        patch.GetPixel(0, 0).Should().Be(patch.GetPixel(3, 0));
        patch.GetPixel(4, 0).Should().Be(image.GetPixel(4, 0)); // a 1-pixel edge block keeps its color
    }

    [Fact]
    public void Patch_covers_only_the_clipped_region_and_leaves_the_source_untouched()
    {
        var image = Gradient(20, 20);
        var before = (byte[])image.Pixels.Clone();

        var patch = Pixelation.Pixelate(image, new Rect(15, -5, 10, 10), blockSize: 3)!;

        patch.Width.Should().Be(5);
        patch.Height.Should().Be(5);
        image.Pixels.Should().Equal(before);
    }

    [Fact]
    public void Block_size_one_is_an_unchanged_copy_and_outside_regions_give_null()
    {
        var image = Gradient(6, 6);

        Pixelation.Pixelate(image, new Rect(1, 1, 3, 3), 1)!.Pixels.Should().Equal(image.Crop(new Rect(1, 1, 3, 3))!.Pixels);
        Pixelation.Pixelate(image, new Rect(10, 10, 3, 3), 4).Should().BeNull();
    }

    [Fact]
    public void Text_sized_detail_is_destroyed()
    {
        // A one-pixel "stroke" inside a 12 px block disappears into the block average.
        var image = PixelBuffer.Create(12, 12);
        for (var y = 0; y < 12; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                image.SetPixel(x, y, x == 5 ? 0xFF000000 : 0xFFFFFFFF);
            }
        }

        var patch = Pixelation.Pixelate(image, image.Bounds, Pixelation.BaseBlockSize)!;

        Enumerable.Range(0, 12).Select(x => patch.GetPixel(x, 6)).Distinct().Should().ContainSingle();
    }

    [Theory]
    [InlineData(1.0, 12)]
    [InlineData(1.5, 18)]
    [InlineData(2.0, 24)]
    [InlineData(0.0, 12)]
    public void Block_size_scales_with_the_display(double scale, int expected) =>
        Pixelation.BlockSizeFor(scale).Should().Be(expected);

    private static PixelBuffer Gradient(int width, int height)
    {
        var image = PixelBuffer.Create(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image.SetPixel(x, y, 0xFF000000 | (uint)(x * 20 << 16) | (uint)(y * 20 << 8) | 0x40);
            }
        }

        return image;
    }
}
