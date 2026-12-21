using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Tests.Rings;

public class RingLabelsTests
{
    private static readonly HashSet<string> Folders = [@"C:\Trip", @"C:\v1.2"];

    [Theory]
    [InlineData(@"C:\a\photo.jpg", "photo.jpg")]
    [InlineData(@"C:\Trip", "Trip")]
    [InlineData(@"C:\Trip\", "Trip")]
    public void One_item_shows_its_name(string path, string expected) =>
        RingLabels.SelectionSummary([path], Folders.Contains).Should().Be(expected);

    [Fact]
    public void Same_extension_shows_the_count_and_type() =>
        RingLabels.SelectionSummary([@"C:\a.jpg", @"C:\b.JPG", @"C:\c.jpg"], Folders.Contains).Should().Be("3 JPG");

    [Fact]
    public void Mixed_types_show_files_folders_or_items()
    {
        RingLabels.SelectionSummary([@"C:\a.jpg", @"C:\b.png"], Folders.Contains).Should().Be("2 files");
        RingLabels.SelectionSummary([@"C:\a", @"C:\b"], Folders.Contains).Should().Be("2 files"); // no extension, not folders
        RingLabels.SelectionSummary([@"C:\Trip", @"C:\v1.2"], Folders.Contains).Should().Be("2 folders"); // a dot in a folder name
        RingLabels.SelectionSummary([@"C:\Trip", @"C:\a.jpg"], Folders.Contains).Should().Be("2 items");
    }

    [Fact]
    public void Nothing_selected_has_no_summary() => RingLabels.SelectionSummary([], Folders.Contains).Should().BeNull();

    [Theory]
    [InlineData("3 JPG", "Images", "explorer", "3 JPG")]
    [InlineData(null, "Dev", "Code", "Dev")]
    [InlineData(null, "default", "chrome", "Chrome")]
    [InlineData(null, "default", "", "HaloDesk")]
    public void Context_title_prefers_selection_then_ring_then_app(string? selection, string ring, string process, string expected) =>
        RingLabels.ContextTitle(selection, ring, process).Should().Be(expected);
}
