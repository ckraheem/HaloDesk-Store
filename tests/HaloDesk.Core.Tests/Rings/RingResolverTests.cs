using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Tests.Rings;

public class RingResolverTests
{
    private static readonly RingItem Slice = new("x", null, "snippet.copy");

    private static readonly RingDefinition Default = new("default", [Slice]);
    private static readonly RingDefinition Images = new("Images", [Slice], new RingMatch(Extensions: [".png", "jpg", ".JPEG"]), Priority: 10);
    private static readonly RingDefinition Documents = new("Documents", [Slice], new RingMatch(Extensions: [".docx", ".pdf"], AllowMixedSelection: true), Priority: 5);
    private static readonly RingDefinition Browser = new("Browser", [Slice], new RingMatch(Processes: ["chrome", "msedge.exe"]), Priority: 5);
    private static readonly RingDefinition Code = new("Code", [Slice], new RingMatch(Processes: ["Code"]));

    private readonly RingResolver _resolver = new();

    private static RingsDocument Doc(params RingDefinition[] rings) => new(rings);

    private RingDefinition Resolve(RingsDocument doc, string process, params string[] files) => _resolver.Resolve(doc, process, files);

    [Fact]
    public void Falls_back_to_default_when_nothing_matches()
    {
        Resolve(Doc(Default, Images, Browser), "notepad").Should().BeSameAs(Default);
    }

    [Fact]
    public void Matches_extension_when_every_file_matches()
    {
        Resolve(Doc(Default, Images), "explorer", @"C:\a.png", @"C:\b.JPG", @"C:\c.jpeg").Should().BeSameAs(Images);
    }

    [Fact]
    public void Extension_rule_accepts_values_with_or_without_dot_in_any_case()
    {
        Resolve(Doc(Default, Images), "explorer", @"C:\photo.JPG").Should().BeSameAs(Images);
    }

    [Fact]
    public void Mixed_selection_does_not_match_a_strict_ring()
    {
        Resolve(Doc(Default, Images), "explorer", @"C:\a.png", @"C:\notes.txt").Should().BeSameAs(Default);
    }

    [Fact]
    public void Mixed_selection_matches_a_ring_that_allows_it()
    {
        Resolve(Doc(Default, Images, Documents), "explorer", @"C:\report.pdf", @"C:\notes.txt").Should().BeSameAs(Documents);
    }

    [Fact]
    public void Mixed_selection_ring_needs_at_least_one_matching_file()
    {
        Resolve(Doc(Default, Documents), "explorer", @"C:\notes.txt", @"C:\b.zip").Should().BeSameAs(Default);
    }

    [Fact]
    public void Files_without_extension_or_folders_do_not_match_extension_rings()
    {
        Resolve(Doc(Default, Images), "explorer", @"C:\Users\me\Pictures").Should().BeSameAs(Default);
    }

    [Fact]
    public void Matches_process_name_ignoring_case_and_exe_suffix()
    {
        Resolve(Doc(Default, Browser), "CHROME").Should().BeSameAs(Browser);
        Resolve(Doc(Default, Browser), "msedge").Should().BeSameAs(Browser);
        Resolve(Doc(Default, Browser), "msedge.exe").Should().BeSameAs(Browser);
    }

    [Fact]
    public void Extension_match_wins_over_process_match()
    {
        // Selecting images on the Desktop while the "process" is explorer, with an explorer process ring present.
        var explorerRing = new RingDefinition("Explorer", [Slice], new RingMatch(Processes: ["explorer"]), Priority: 100);

        Resolve(Doc(Default, explorerRing, Images), "explorer", @"C:\a.png").Should().BeSameAs(Images);
    }

    [Fact]
    public void Process_match_applies_when_selection_matches_no_extension_ring()
    {
        var explorerRing = new RingDefinition("Explorer", [Slice], new RingMatch(Processes: ["explorer"]));

        Resolve(Doc(Default, explorerRing, Images), "explorer", @"C:\a.txt").Should().BeSameAs(explorerRing);
    }

    [Fact]
    public void Highest_priority_wins_among_matching_rings()
    {
        var lowImages = Images with { Name = "Low", Priority = 1 };
        var highImages = Images with { Name = "High", Priority = 50 };

        Resolve(Doc(Default, lowImages, highImages), "explorer", @"C:\a.png").Should().BeSameAs(highImages);
    }

    [Fact]
    public void Equal_priority_goes_to_the_first_ring_in_file_order()
    {
        var first = Browser with { Name = "First" };
        var second = Browser with { Name = "Second" };

        Resolve(Doc(Default, first, second), "chrome").Should().BeSameAs(first);
    }

    [Fact]
    public void Ring_with_extensions_and_processes_needs_both()
    {
        var vsCodeImages = new RingDefinition("CodeImages", [Slice], new RingMatch(Processes: ["Code"], Extensions: [".png"]), Priority: 99);

        Resolve(Doc(Default, vsCodeImages, Images), "explorer", @"C:\a.png").Should().BeSameAs(Images);
        Resolve(Doc(Default, vsCodeImages, Images), "Code", @"C:\a.png").Should().BeSameAs(vsCodeImages);
    }

    [Fact]
    public void Process_ring_is_not_chosen_by_an_unrelated_selection()
    {
        Resolve(Doc(Default, Code), "notepad", @"C:\a.png").Should().BeSameAs(Default);
    }

    [Fact]
    public void Default_ring_name_is_case_insensitive()
    {
        var upper = Default with { Name = "DEFAULT" };

        Resolve(Doc(upper, Browser), "notepad").Should().BeSameAs(upper);
    }
}
