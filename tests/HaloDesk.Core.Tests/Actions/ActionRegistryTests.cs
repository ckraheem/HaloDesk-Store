using HaloDesk.Core.Actions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Core.Tests.Actions;

public class ActionRegistryTests
{
    [Fact]
    public void Finds_actions_by_id_case_insensitively()
    {
        var action = FakeAction("launch.url");
        var registry = new ActionRegistry([action], NullLogger<ActionRegistry>.Instance);

        registry.TryGet("Launch.URL", out var found).Should().BeTrue();
        found.Should().BeSameAs(action);
    }

    [Fact]
    public void Returns_false_for_unknown_id()
    {
        var registry = new ActionRegistry([FakeAction("a")], NullLogger<ActionRegistry>.Instance);

        registry.TryGet("missing", out var found).Should().BeFalse();
        found.Should().BeNull();
    }

    [Fact]
    public void Keeps_first_registration_for_duplicate_ids()
    {
        var first = FakeAction("dup");
        var second = FakeAction("dup");

        var registry = new ActionRegistry([first, second], NullLogger<ActionRegistry>.Instance);

        registry.All.Should().ContainSingle().Which.Should().BeSameAs(first);
    }

    [Fact]
    public void AddRadialAction_registers_through_DI()
    {
        var services = new ServiceCollection()
            .AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>))
            .AddActionRegistry()
            .AddRadialAction<TestAction>()
            .AddRadialAction<TestAction>(); // idempotent

        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IActionRegistry>();

        registry.All.Should().ContainSingle();
        registry.TryGet("test.action", out _).Should().BeTrue();
    }

    private static IRadialAction FakeAction(string id)
    {
        var action = Substitute.For<IRadialAction>();
        action.Id.Returns(id);
        return action;
    }

    private sealed class TestAction : IRadialAction
    {
        public string Id => "test.action";

        public string Title => "Test";

        public string Icon => "*";

        public bool RequiresConfirmation => false;

        public bool CanExecute(ActionContext context) => true;

        public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct) =>
            Task.FromResult(ActionResult.Ok);
    }
}
