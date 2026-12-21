using HaloDesk.Actions.Focus;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Focus;
using HaloDesk.Core.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Focus;

public sealed class FocusActionTests : IDisposable
{
    private readonly FakeTimeProvider _time = new();
    private readonly FocusTimer _timer;
    private readonly IConfigStore _config = Substitute.For<IConfigStore>();
    private readonly IToastService _toast = Substitute.For<IToastService>();
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-focus-").FullName;

    public FocusActionTests()
    {
        _timer = new FocusTimer(_time);
        _config.Settings.Returns(AppSettings.Default);
    }

    public void Dispose()
    {
        _timer.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task Start_uses_the_settings_lengths()
    {
        _config.Settings.Returns(AppSettings.Default with { FocusMinutes = 30, BreakMinutes = 10 });

        var result = await Run(new FocusStartAction(_timer, _config));

        result.Message.Should().Be("Focus for 30 min, then a 10 min break");
        _timer.Snapshot.Should().Match<FocusSnapshot>(s => s.Phase == FocusPhase.Focus && s.Duration == TimeSpan.FromMinutes(30));
    }

    [Fact]
    public async Task Start_arguments_override_the_settings()
    {
        var result = await Run(new FocusStartAction(_timer, _config), ("minutes", "50"), ("break", "0"));

        result.Message.Should().Be("Focus for 50 min");
        _timer.Snapshot.Duration.Should().Be(TimeSpan.FromMinutes(50));
    }

    [Theory]
    [InlineData("minutes", "0")]
    [InlineData("minutes", "lots")]
    [InlineData("break", "90")]
    public async Task Invalid_lengths_fail_without_starting(string key, string value)
    {
        var result = await Run(new FocusStartAction(_timer, _config), (key, value));

        result.Success.Should().BeFalse();
        _timer.Snapshot.Phase.Should().Be(FocusPhase.Idle);
    }

    [Fact]
    public async Task Slices_follow_the_timer_state()
    {
        var start = new FocusStartAction(_timer, _config);
        var pause = new FocusPauseAction(_timer);
        var stop = new FocusStopAction(_timer);

        start.CanExecute(ActionContext.Empty).Should().BeTrue();
        pause.CanExecute(ActionContext.Empty).Should().BeFalse();
        stop.CanExecute(ActionContext.Empty).Should().BeFalse();

        await Run(start);
        start.CanExecute(ActionContext.Empty).Should().BeFalse();
        pause.Title.Should().Be("Pause");

        _time.Advance(TimeSpan.FromMinutes(1));
        (await Run(pause)).Message.Should().Be("Paused with 24:00 left");
        pause.Title.Should().Be("Resume");
        (await Run(pause)).Message.Should().Be("Resumed: 24:00 left");

        (await Run(stop)).Message.Should().Be("Focus session stopped");
        _timer.Snapshot.Phase.Should().Be(FocusPhase.Idle);
        start.CanExecute(ActionContext.Empty).Should().BeTrue();
    }

    [Fact]
    public void Notifier_toasts_at_the_end_of_each_phase_and_logs_only_when_enabled()
    {
        var logPath = Path.Combine(_dir, "focus-log.csv");
        using var notifier = new FocusNotifier(_timer, _toast, _config, logPath, NullLogger<FocusNotifier>.Instance);
        notifier.Start();

        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(25));
        _toast.Received(1).Show("Focus session done (25 min). Take a 5 min break.", ToastKind.Success);
        File.Exists(logPath).Should().BeFalse(); // focusLog is off by default

        _time.Advance(TimeSpan.FromMinutes(5));
        _toast.Received(1).Show(Arg.Is<string>(s => s.StartsWith("Break over", StringComparison.Ordinal)), ToastKind.Info);

        _config.Settings.Returns(AppSettings.Default with { FocusLog = true });
        _timer.StartFocus(TimeSpan.FromMinutes(1), TimeSpan.Zero);
        _time.Advance(TimeSpan.FromMinutes(1));
        File.ReadAllLines(logPath).Should().HaveCount(2).And.StartWith(FocusLog.Header);
    }

    private static Task<ActionResult> Run(IRadialAction action, params (string Key, string Value)[] args) =>
        action.ExecuteAsync(ActionContext.Empty, args.ToDictionary(a => a.Key, a => a.Value), TestContext.Current.CancellationToken);
}
