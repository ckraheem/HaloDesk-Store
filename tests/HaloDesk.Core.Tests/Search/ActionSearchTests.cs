using HaloDesk.Core.Actions;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Search;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Core.Tests.Search;

public class ActionSearchTests
{
    private static readonly RingsDocument Rings = new(
    [
        new RingDefinition("default",
        [
            new RingItem("Notepad", null, "launch.app", new Dictionary<string, string> { ["path"] = "notepad" }),
            new RingItem("Snippets", null, null, Items:
            [
                new RingItem("Thanks!", null, "snippet.paste", new Dictionary<string, string> { ["text"] = "Thanks!" }),
                new RingItem("Paste note", null, "snippet.paste", new Dictionary<string, string> { ["text"] = "n" }),
            ]),
            new RingItem(null, null, "launch.url", new Dictionary<string, string> { ["url"] = "https://x" }),
        ]),
        new RingDefinition("Browser",
        [
            new RingItem("Notepad", null, "launch.app", new Dictionary<string, string> { ["path"] = "notepad" }), // duplicate
            new RingItem("New tab", null, "launch.url", new Dictionary<string, string> { ["url"] = "https://y" }),
        ], new RingMatch(Processes: ["chrome"])),
    ]);

    private static readonly IActionRegistry Registry = new ActionRegistry(
    [
        Action("launch.app", "Launch app"),
        Action("launch.url", "Open URL"),
        Action("snippet.paste", "Paste snippet"),
        Action("timer.start", "Start focus timer"),
    ], NullLogger<ActionRegistry>.Instance);

    [Fact]
    public void Empty_query_returns_nothing() =>
        ActionSearch.Search("  ", Rings, Registry).Should().BeEmpty();

    [Fact]
    public void Finds_slices_inside_nested_rings_with_their_args()
    {
        var results = ActionSearch.Search("thank", Rings, Registry);

        results.Should().ContainSingle().Which.Args!["text"].Should().Be("Thanks!");
    }

    [Fact]
    public void Prefix_matches_rank_above_word_and_substring_matches()
    {
        var results = ActionSearch.Search("n", Rings, Registry).Select(r => r.Title).ToList();

        // "Notepad" and "New tab" start with n; "Paste note" has a word starting with n.
        results.Take(2).Should().BeEquivalentTo(["Notepad", "New tab"]);
        results.IndexOf("Paste note").Should().BeGreaterThan(1);
    }

    [Fact]
    public void Duplicate_slices_across_rings_appear_once()
    {
        ActionSearch.Search("notepad", Rings, Registry).Should().ContainSingle();
    }

    [Fact]
    public void Untitled_slices_use_the_action_title()
    {
        ActionSearch.Search("open url", Rings, Registry).Should().ContainSingle().Which.Title.Should().Be("Open URL");
    }

    [Fact]
    public void Registered_actions_not_used_by_any_ring_are_searchable()
    {
        var result = ActionSearch.Search("focus", Rings, Registry).Should().ContainSingle().Subject;

        result.ActionId.Should().Be("timer.start");
        result.Title.Should().Be("Start focus timer");
    }

    [Fact]
    public void Matches_on_action_id()
    {
        ActionSearch.Search("snippet.paste", Rings, Registry).Should().HaveCount(2);
    }

    [Fact]
    public void Action_id_matches_only_at_segment_starts()
    {
        // "th" is inside "launch.path" but must not pull in every launch slice.
        ActionSearch.Search("th", Rings, Registry).Select(r => r.Title).Should().Equal("Thanks!");
        ActionSearch.Search("paste", Rings, Registry).Select(r => r.Title).Should().Contain(["Thanks!", "Paste note"]);
    }

    [Fact]
    public void Results_are_capped_at_eight()
    {
        var many = new RingsDocument([new RingDefinition("default",
            Enumerable.Range(0, 8).Select(i => new RingItem($"Item {i}", null, "a")).ToList()),
            new RingDefinition("More", Enumerable.Range(8, 8).Select(i => new RingItem($"Item {i}", null, "a")).ToList(), new RingMatch(Processes: ["x"]))]);

        ActionSearch.Search("item", many, Registry).Should().HaveCount(8);
    }

    private static IRadialAction Action(string id, string title)
    {
        var action = Substitute.For<IRadialAction>();
        action.Id.Returns(id);
        action.Title.Returns(title);
        return action;
    }
}
