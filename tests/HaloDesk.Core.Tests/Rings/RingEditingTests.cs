using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.Core.Tests.Rings;

/// <summary>Phase 8 acceptance: what the ring editor edits round-trips to rings.json and back with no data loss.</summary>
public class RingEditingTests
{
    /// <summary>Every field the schema has, including the rarely used ones.</summary>
    private const string EverythingJson = """
        {
          "version": 1,
          "rings": [
            {
              "name": "default",
              "items": [
                { "title": "Notepad", "icon": "\uE70B", "description": "Opens Notepad", "subtitle": "editor", "actionId": "launch.app", "args": { "path": "notepad", "arg1": "C:\\a b\\\"quoted\".txt", "arg2": "& calc" } },
                { "provider": "clipboard.history", "args": { "count": "3" } },
                {
                  "title": "Level 2",
                  "items": [
                    { "actionId": "snippet.paste", "args": { "text": "Line 1\r\nLine 2 — ünïcødé 😀" } },
                    { "title": "Level 3", "icon": "\uE712", "items": [ { "actionId": "clipboard.newGuid" } ] }
                  ]
                },
                { "actionId": "focus.pause" }
              ]
            },
            {
              "name": "Images",
              "priority": 10,
              "match": { "extensions": [ ".png", ".jpg" ], "allowMixedSelection": true },
              "items": [ { "actionId": "image.convert", "args": { "format": "png" } } ]
            },
            {
              "name": "Mixed match",
              "priority": -3,
              "match": { "processes": [ "chrome", "Code" ], "extensions": [ ".md" ] },
              "items": [ { "title": "", "actionId": "launch.url", "args": { "url": "https://example.com/?a=1&b=2" } } ]
            }
          ]
        }
        """;

    public static TheoryData<string> ShippedRings() =>
    [
        DefaultConfig.RingsJson,
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase3.json")),
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase6.json")),
        EverythingJson.Replace("\"title\": \"\", ", string.Empty, StringComparison.Ordinal),
    ];

    [Theory]
    [MemberData(nameof(ShippedRings))]
    public void Draft_round_trip_loses_nothing(string json)
    {
        var original = ConfigParser.ParseRings(json).Value!;

        var edited = RingsDraft.From(original).ToDocument();
        var saved = ConfigParser.SerializeRings(edited);
        var reloaded = ConfigParser.ParseRings(saved);

        reloaded.IsSuccess.Should().BeTrue(string.Join("; ", reloaded.Errors));
        ConfigParser.SerializeRings(reloaded.Value!).Should().Be(ConfigParser.SerializeRings(original));
        DeepEqual(reloaded.Value!, original);
    }

    [Fact]
    public void Every_field_survives_including_unicode_args_and_three_levels()
    {
        var original = ConfigParser.ParseRings(EverythingJson).Value!;
        var back = ConfigParser.ParseRings(ConfigParser.SerializeRings(RingsDraft.From(original).ToDocument())).Value!;

        var first = back.Default.Items[0];
        first.Description.Should().Be("Opens Notepad");
        first.Icon.Should().Be("\uE70B");
        first.Args!["arg1"].Should().Be("C:\\a b\\\"quoted\".txt");
        first.Args.Keys.Should().Equal("path", "arg1", "arg2"); // argument order is kept
        back.Default.Items[1].Provider.Should().Be("clipboard.history");
        back.Default.Items[1].Args!["count"].Should().Be("3");
        back.Default.Items[2].Items![0].Args!["text"].Should().Be("Line 1\r\nLine 2 — ünïcødé 😀");
        back.Default.Items[2].Items![1].Items![0].ActionId.Should().Be("clipboard.newGuid");
        back.Find("Images")!.Match!.AllowMixedSelection.Should().BeTrue();
        back.Find("Mixed match")!.Priority.Should().Be(-3);
        back.Find("Mixed match")!.Items[0].Title.Should().BeNull(); // an empty title means "use the action's"
    }

    [Fact]
    public void Edits_made_in_the_draft_are_what_gets_saved()
    {
        var draft = RingsDraft.From(ConfigParser.ParseRings(EverythingJson).Value!);
        var images = draft.Rings.Single(r => r.Name == "Images");

        images.Name = "Pictures";
        images.Processes.Add("mspaint");
        images.Extensions.Remove(".jpg");
        images.AllowMixedSelection = false;
        var slice = SliceDraft.ForAction("files.open");
        slice.Args.Add(new ArgDraft("note", "x"));
        images.Slices.Insert(0, slice);
        images.Slices.Move(0, 1);
        images.Slices[0].Title = "To PNG";

        var reloaded = ConfigParser.ParseRings(ConfigParser.SerializeRings(draft.ToDocument())).Value!;
        var pictures = reloaded.Find("Pictures")!;
        pictures.Match!.Processes.Should().Equal("mspaint");
        pictures.Match.Extensions.Should().Equal(".png");
        pictures.Match.AllowMixedSelection.Should().BeFalse();
        pictures.Items.Select(i => i.ActionId).Should().Equal("image.convert", "files.open");
        pictures.Items[0].Title.Should().Be("To PNG");
        pictures.Items[1].Args!["note"].Should().Be("x");
    }

    [Fact]
    public void Changing_a_slice_kind_keeps_only_that_kind_of_data()
    {
        var slice = SliceDraft.From(new RingItem("Sub", null, null, Items: [new RingItem(null, null, "clipboard.upper")]));
        slice.Kind = SliceKind.Action;
        slice.ActionId = "launch.app";
        slice.Args.Add(new ArgDraft(string.Empty, "ignored")); // a row with no name is not saved

        var item = slice.ToItem();

        item.Items.Should().BeNull();
        item.ActionId.Should().Be("launch.app");
        item.Args.Should().BeNull();
    }

    [Fact]
    public void Changed_bubbles_up_from_nested_arguments()
    {
        var draft = RingsDraft.From(ConfigParser.ParseRings(EverythingJson).Value!);
        var changes = 0;
        draft.Changed += (_, _) => changes++;

        draft.Rings[0].Slices[2].Children[0].Args[0].Value = "new text";
        draft.Rings[0].Slices[2].Children[1].Children.Add(SliceDraft.ForAction("clipboard.lower"));

        changes.Should().Be(2);
    }

    [Fact]
    public void Inline_checks_block_more_than_eight_slices_and_empty_names()
    {
        var ring = new RingDraft("x");
        for (var i = 0; i < 7; i++)
        {
            ring.Slices.Add(SliceDraft.ForAction("clipboard.upper"));
        }

        RingDraft.HasRoom(ring.Slices).Should().BeTrue();
        ring.Slices.Add(SliceDraft.ForAction("clipboard.upper"));
        RingDraft.HasRoom(ring.Slices).Should().BeFalse();
        RingDraft.SlicesError(ring.Slices).Should().BeNull();

        ring.Slices.Add(SliceDraft.ForAction("clipboard.upper"));
        RingDraft.SlicesError(ring.Slices).Should().Contain("at most 8");

        ring.Name = "  ";
        ring.NameError.Should().NotBeNull();
        RingDraft.SlicesError([]).Should().Contain("at least one");
    }

    [Fact]
    public void Providers_count_their_slots()
    {
        var provider = SliceDraft.From(new RingItem(null, null, null, new Dictionary<string, string> { ["count"] = "7" }, Provider: "clipboard.history"));
        List<SliceDraft> slices = [provider, SliceDraft.ForAction("clipboard.upper")];

        provider.Slots.Should().Be(7);
        RingDraft.SlotCount(slices).Should().Be(8);
        RingDraft.HasRoom(slices).Should().BeFalse();
    }

    [Fact]
    public void Whole_document_validation_matches_loading_rules()
    {
        var draft = RingsDraft.From(ConfigParser.ParseRings(EverythingJson).Value!);
        draft.Validate().Should().BeEmpty();

        draft.Rings[1].Name = "Mixed match"; // duplicate
        draft.Rings[2].Processes.Clear();
        draft.Rings[2].Extensions.Clear(); // no match rule left
        for (var i = 0; i < 8; i++)
        {
            draft.Rings[0].Slices.Add(SliceDraft.ForAction("clipboard.upper"));
        }

        var errors = draft.Validate().Select(e => e.Message).ToList();
        errors.Should().Contain(m => m.Contains("more than once"));
        errors.Should().Contain(m => m.Contains("match"));
        errors.Should().Contain(m => m.Contains("at most 8"));
    }

    [Fact]
    public void Built_in_rings_are_recognized_by_name()
    {
        new RingDraft("default").IsBuiltIn.Should().BeTrue();
        new RingDraft("CLIPBOARD").IsBuiltIn.Should().BeTrue();
        new RingDraft("Dev").IsBuiltIn.Should().BeFalse();
    }

    [Fact]
    public void Clone_is_deep()
    {
        var draft = RingsDraft.From(ConfigParser.ParseRings(EverythingJson).Value!);
        var copy = draft.Rings[0].Clone(draft.FreeName("default"));

        copy.Name.Should().Be("default 2");
        copy.Slices[0].Args[0].Value = "changed";
        draft.Rings[0].Slices[0].Args[0].Value.Should().Be("notepad");
    }

    private static void DeepEqual(RingsDocument actual, RingsDocument expected)
    {
        actual.Version.Should().Be(expected.Version);
        actual.Rings.Should().HaveCount(expected.Rings.Count);
        for (var i = 0; i < expected.Rings.Count; i++)
        {
            var a = actual.Rings[i];
            var e = expected.Rings[i];
            a.Name.Should().Be(e.Name);
            a.Priority.Should().Be(e.Priority);
            (a.Match?.Processes ?? []).Should().Equal(e.Match?.Processes ?? []);
            (a.Match?.Extensions ?? []).Should().Equal(e.Match?.Extensions ?? []);
            (a.Match?.AllowMixedSelection ?? false).Should().Be(e.Match?.AllowMixedSelection ?? false);
            Items(a.Items, e.Items);
        }
    }

    private static void Items(IReadOnlyList<RingItem> actual, IReadOnlyList<RingItem> expected)
    {
        actual.Should().HaveCount(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var a = actual[i];
            var e = expected[i];
            (a.Title, a.Icon, a.ActionId, a.Provider, a.Description).Should().Be((e.Title, e.Icon, e.ActionId, e.Provider, e.Description));
            (a.Args ?? new Dictionary<string, string>()).Should().Equal(e.Args ?? new Dictionary<string, string>());
            if (e.Items is null)
            {
                a.Items.Should().BeNull();
            }
            else
            {
                Items(a.Items!, e.Items);
            }
        }
    }
}
