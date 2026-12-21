using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.Core.Tests.Rings;

public class ActionUsageTests
{
    [Fact]
    public void Finds_each_action_with_the_submenus_it_sits_in()
    {
        var encode = new SliceDraft(SliceKind.Submenu) { Title = "Encode" };
        encode.Children.Add(SliceDraft.ForAction("clipboard.base64Encode"));
        var more = new SliceDraft(SliceKind.Submenu);
        more.Children.Add(SliceDraft.ForAction("clipboard.upper"));
        encode.Children.Add(more);
        var slices = new[] { SliceDraft.ForAction("clipboard.upper"), encode, new SliceDraft(SliceKind.Provider) { Provider = "clipboard.history" } };

        var usage = ActionUsage.Find(slices);

        usage.Should().HaveCount(2);
        usage["clipboard.upper"].Should().Equal(ActionUsage.TopLevel, "Encode › Submenu");
        usage["CLIPBOARD.BASE64ENCODE"].Should().Equal("Encode");
    }

    [Fact]
    public void An_empty_ring_uses_nothing() => ActionUsage.Find([]).Should().BeEmpty();
}
