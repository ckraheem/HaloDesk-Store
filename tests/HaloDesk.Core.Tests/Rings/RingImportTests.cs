using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.Core.Tests.Rings;

public class RingImportTests
{
    private static readonly RingsDocument Existing = new(
    [
        Ring("default"),
        Ring("Dev", "devenv"),
    ]);

    [Fact]
    public void New_names_are_appended_unchanged()
    {
        var (merged, names) = RingImport.Merge(Existing, [Ring("Office", "winword")]);

        merged.Rings.Select(r => r.Name).Should().Equal("default", "Dev", "Office");
        names.Should().Equal("Office");
    }

    [Fact]
    public void Clashes_are_renamed_and_nothing_is_overwritten()
    {
        var (merged, names) = RingImport.Merge(Existing, [Ring("dev", "code"), Ring("default"), Ring("Dev", "rider64")]);

        names.Should().Equal("dev (imported)", "default (imported)", "Dev (imported 2)");
        merged.Rings[1].Match!.Processes.Should().Equal("devenv"); // the existing Dev ring is untouched
        merged.Rings.Should().HaveCount(5);
    }

    [Fact]
    public void A_renamed_default_needs_a_match_rule_like_any_other_ring()
    {
        var (merged, _) = RingImport.Merge(Existing, [Ring("default")]);

        ConfigParser.Validate(merged).Should().Contain(e => e.Message.Contains("default (imported)") && e.Message.Contains("match"));
    }

    [Theory]
    [InlineData("New ring", "New ring 2")]
    [InlineData("Dev (imported)", "Dev (imported 3)")]
    public void Free_names_count_up(string wanted, string expected) =>
        RingImport.FreeName(wanted, ["New ring", "dev (imported)", "Dev (imported 2)"]).Should().Be(expected);

    [Fact]
    public void Exported_fragments_import_without_a_default_ring()
    {
        var json = ConfigParser.SerializeRings(new RingsDocument([Ring("Office", "winword")]));

        var result = ConfigParser.ParseRingsFragment(json);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Rings.Single().Name.Should().Be("Office");
        ConfigParser.ParseRings(json).IsSuccess.Should().BeFalse(); // as a whole rings.json it would lack "default"
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "rings": [] }""")]
    [InlineData("""{ "rings": [ { "name": "x", "match": { "processes": [ "a" ] }, "items": [] } ] }""")]
    public void Bad_import_files_are_rejected(string json) => ConfigParser.ParseRingsFragment(json).IsSuccess.Should().BeFalse();

    [Fact]
    public void Serialized_rings_have_no_computed_properties()
    {
        var json = ConfigParser.SerializeRings(DefaultConfig.Rings);

        json.Should().NotContain("isSubmenu").And.NotContain("isProvider").And.NotContain("hasProcesses").And.NotContain("\"default\": {");
        json.Should().Contain("\\uE70B"); // icons stay readable code points
        json.Should().NotContain("\"priority\": 0");
    }

    private static RingDefinition Ring(string name, params string[] processes) =>
        new(name, [new RingItem(null, null, "clipboard.upper")], processes.Length == 0 ? null : new RingMatch(processes));
}
