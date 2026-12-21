using HaloDesk.Core.Focus;
using Microsoft.Extensions.Time.Testing;

namespace HaloDesk.Core.Tests.Focus;

public sealed class FocusTimerTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 22, 9, 0, 0, TimeSpan.Zero));
    private readonly FocusTimer _timer;
    private readonly List<FocusCompletion> _completed = [];

    public FocusTimerTests()
    {
        _timer = new FocusTimer(_time);
        _timer.Completed += (_, e) => _completed.Add(e);
    }

    public void Dispose() => _timer.Dispose();

    [Fact]
    public void Idle_until_started()
    {
        _timer.Snapshot.Should().Be(FocusSnapshot.Idle);
        _timer.Pause().Should().BeFalse();
        _timer.Unpause().Should().BeFalse();
        _timer.Cancel().Should().BeFalse();
    }

    [Fact]
    public void Counts_down_and_reports_the_remaining_share()
    {
        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(10));

        var snapshot = _timer.Snapshot;
        snapshot.Phase.Should().Be(FocusPhase.Focus);
        snapshot.Remaining.Should().Be(TimeSpan.FromMinutes(15));
        snapshot.RemainingFraction.Should().BeApproximately(0.6, 1e-9);
        snapshot.RemainingText.Should().Be("15:00");
    }

    [Fact]
    public void Pause_freezes_the_countdown_until_unpaused()
    {
        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(5));

        _timer.Pause().Should().BeTrue();
        _time.Advance(TimeSpan.FromHours(1));
        _timer.Snapshot.Should().Match<FocusSnapshot>(s => s.IsPaused && s.Remaining == TimeSpan.FromMinutes(20));
        _completed.Should().BeEmpty();

        _timer.Unpause().Should().BeTrue();
        _time.Advance(TimeSpan.FromMinutes(19));
        _completed.Should().BeEmpty();
        _time.Advance(TimeSpan.FromMinutes(1));
        _completed.Should().ContainSingle(c => c.Phase == FocusPhase.Focus);
    }

    [Fact]
    public void Focus_end_starts_the_break_and_the_break_end_returns_to_idle()
    {
        var start = _time.GetUtcNow();
        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));

        _time.Advance(TimeSpan.FromMinutes(25));

        _completed.Should().ContainSingle();
        _completed[0].Should().Be(new FocusCompletion(FocusPhase.Focus, start, start.AddMinutes(25), TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5)));
        _timer.Snapshot.Phase.Should().Be(FocusPhase.Break);
        _timer.Snapshot.Remaining.Should().Be(TimeSpan.FromMinutes(5));

        _time.Advance(TimeSpan.FromMinutes(5));

        _completed.Should().HaveCount(2);
        _completed[1].Phase.Should().Be(FocusPhase.Break);
        _timer.Snapshot.Should().Be(FocusSnapshot.Idle);
    }

    [Fact]
    public void No_break_goes_straight_back_to_idle()
    {
        _timer.StartFocus(TimeSpan.FromMinutes(1), TimeSpan.Zero);

        _time.Advance(TimeSpan.FromMinutes(1));

        _completed.Should().ContainSingle(c => c.NextBreak == TimeSpan.Zero);
        _timer.Snapshot.Phase.Should().Be(FocusPhase.Idle);
    }

    [Fact]
    public void Cancel_ends_the_session_without_completing_it()
    {
        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(3));

        _timer.Cancel().Should().BeTrue();
        _time.Advance(TimeSpan.FromHours(1));

        _completed.Should().BeEmpty();
        _timer.Snapshot.Phase.Should().Be(FocusPhase.Idle);
    }

    [Fact]
    public void Starting_again_replaces_the_running_session()
    {
        _timer.StartFocus(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(20));
        _timer.StartFocus(TimeSpan.FromMinutes(10), TimeSpan.Zero);

        _time.Advance(TimeSpan.FromMinutes(6)); // the first session would have ended here
        _completed.Should().BeEmpty();
        _time.Advance(TimeSpan.FromMinutes(4));
        _completed.Should().ContainSingle(c => c.Planned == TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Changed_fires_for_state_changes()
    {
        var changes = 0;
        _timer.Changed += (_, _) => changes++;

        _timer.StartFocus(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _timer.Pause();
        _timer.Unpause();
        _time.Advance(TimeSpan.FromMinutes(1)); // focus -> break
        _timer.Cancel();

        changes.Should().Be(5);
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(0.2, "0:01")] // rounds up, so 0:00 only at the very end
    [InlineData(59, "0:59")]
    [InlineData(1500, "25:00")]
    [InlineData(5999, "99:59")]
    public void Remaining_text_is_minutes_and_seconds(double seconds, string expected) =>
        new FocusSnapshot(FocusPhase.Focus, false, TimeSpan.FromSeconds(seconds), TimeSpan.FromHours(2)).RemainingText.Should().Be(expected);
}
