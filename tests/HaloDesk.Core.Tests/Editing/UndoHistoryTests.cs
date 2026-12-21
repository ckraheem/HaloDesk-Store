using HaloDesk.Core.Editing;

namespace HaloDesk.Core.Tests.Editing;

public class UndoHistoryTests
{
    [Fact]
    public void Undo_and_redo_walk_the_history()
    {
        var history = new UndoHistory<string>("a");
        history.Push("b");
        history.Push("c");

        history.Undo().Should().BeTrue();
        history.Current.Should().Be("b");
        history.Undo().Should().BeTrue();
        history.Current.Should().Be("a");
        history.Undo().Should().BeFalse();
        history.Current.Should().Be("a");

        history.Redo().Should().BeTrue();
        history.Redo().Should().BeTrue();
        history.Current.Should().Be("c");
        history.Redo().Should().BeFalse();
    }

    [Fact]
    public void Push_after_undo_discards_the_redo_list()
    {
        var history = new UndoHistory<int>(0);
        history.Push(1);
        history.Push(2);
        history.Undo();

        history.Push(3);

        history.CanRedo.Should().BeFalse();
        history.Undo();
        history.Current.Should().Be(1);
    }

    [Fact]
    public void Oldest_steps_are_dropped_beyond_capacity()
    {
        var history = new UndoHistory<int>(0, capacity: 3);
        for (var i = 1; i <= 5; i++)
        {
            history.Push(i);
        }

        history.UndoCount.Should().Be(3);
        while (history.Undo())
        {
        }

        history.Current.Should().Be(2);
    }

    [Fact]
    public void Changed_fires_for_every_state_change_only()
    {
        var history = new UndoHistory<int>(0);
        var count = 0;
        history.Changed += (_, _) => count++;

        history.Push(1);
        history.Undo();
        history.Undo(); // nothing to undo
        history.Redo();
        history.Redo(); // nothing to redo

        count.Should().Be(3);
        history.CanUndo.Should().BeTrue();
    }
}
