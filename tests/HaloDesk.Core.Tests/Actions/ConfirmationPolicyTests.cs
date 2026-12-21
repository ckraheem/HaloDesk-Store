using HaloDesk.Core.Actions;
using NSubstitute;

namespace HaloDesk.Core.Tests.Actions;

public class ConfirmationPolicyTests
{
    private static readonly Dictionary<string, string> NoArgs = [];

    [Fact]
    public void Plain_actions_follow_RequiresConfirmation()
    {
        var safe = Substitute.For<IRadialAction>();
        var risky = Substitute.For<IRadialAction>();
        risky.RequiresConfirmation.Returns(true);
        risky.Title.Returns("Delete things");

        ConfirmationPolicy.For(safe, ActionContext.Empty, NoArgs).Should().BeNull();
        ConfirmationPolicy.For(risky, ActionContext.Empty, NoArgs).Should().Be(new ConfirmationPrompt("Run \"Delete things\"?"));
    }

    [Fact]
    public void Confirmable_actions_decide_from_their_arguments_and_describe_themselves()
    {
        var action = Substitute.For<IConfirmableAction>();
        action.RequiresConfirmation.Returns(true);
        var prompt = new ConfirmationPrompt("Run \"git pull\"?", "git pull", Elevated: false);
        action.Describe(default!, default!).ReturnsForAnyArgs(prompt);

        action.NeedsConfirmation(default!).ReturnsForAnyArgs(true);
        ConfirmationPolicy.For(action, ActionContext.Empty, NoArgs).Should().Be(prompt);

        // "confirm": "false" on a cmd.run slice: the item opted out, RequiresConfirmation notwithstanding.
        action.NeedsConfirmation(default!).ReturnsForAnyArgs(false);
        ConfirmationPolicy.For(action, ActionContext.Empty, NoArgs).Should().BeNull();
    }
}
