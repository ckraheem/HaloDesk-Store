namespace HaloDesk.Core.Focus;

/// <summary>Focus Dial phases.</summary>
public enum FocusPhase
{
    /// <summary>No session.</summary>
    Idle,

    /// <summary>A focus session.</summary>
    Focus,

    /// <summary>A break.</summary>
    Break,
}

/// <summary>The timer's state at one moment.</summary>
/// <param name="Phase">Phase.</param>
/// <param name="IsPaused">Whether the countdown is paused.</param>
/// <param name="Remaining">Time left in the phase.</param>
/// <param name="Duration">Length of the phase.</param>
public sealed record FocusSnapshot(FocusPhase Phase, bool IsPaused, TimeSpan Remaining, TimeSpan Duration)
{
    /// <summary>Gets the idle state.</summary>
    public static FocusSnapshot Idle { get; } = new(FocusPhase.Idle, false, TimeSpan.Zero, TimeSpan.Zero);

    /// <summary>Gets the share of the phase still to go, 1 at the start and 0 at the end.</summary>
    public double RemainingFraction => Duration <= TimeSpan.Zero ? 0 : Math.Clamp(Remaining / Duration, 0, 1);

    /// <summary>Gets the remaining time as <c>m:ss</c> (rounded up, so 0:00 only at the very end).</summary>
    public string RemainingText
    {
        get
        {
            var seconds = (long)Math.Ceiling(Math.Max(0, Remaining.TotalSeconds));
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
        }
    }
}

/// <summary>A phase that ran to the end.</summary>
/// <param name="Phase">The phase that finished.</param>
/// <param name="StartedAt">When it started.</param>
/// <param name="EndedAt">When it ended.</param>
/// <param name="Planned">Its planned length (pauses excluded).</param>
/// <param name="NextBreak">The break that started automatically, if any.</param>
public sealed record FocusCompletion(FocusPhase Phase, DateTimeOffset StartedAt, DateTimeOffset EndedAt, TimeSpan Planned, TimeSpan NextBreak);

/// <summary>The Focus Dial's Pomodoro timer. It runs independently of the ring, so it survives the ring closing and reopening.</summary>
public interface IFocusTimer
{
    /// <summary>Raised when the phase, pause state or schedule changes (not every second). May be raised on any thread.</summary>
    event EventHandler? Changed;

    /// <summary>Raised when a focus session or break runs to the end. May be raised on any thread.</summary>
    event EventHandler<FocusCompletion>? Completed;

    /// <summary>Gets the current state.</summary>
    FocusSnapshot Snapshot { get; }

    /// <summary>Starts a focus session, replacing any running phase. A break of <paramref name="breakLength"/> follows automatically.</summary>
    /// <param name="length">Focus length.</param>
    /// <param name="breakLength">Break length; zero for none.</param>
    void StartFocus(TimeSpan length, TimeSpan breakLength);

    /// <summary>Pauses the countdown.</summary>
    /// <returns><see langword="true"/> if it was running.</returns>
    bool Pause();

    /// <summary>Resumes a paused countdown.</summary>
    /// <returns><see langword="true"/> if it was paused.</returns>
    bool Unpause();

    /// <summary>Cancels the current phase.</summary>
    /// <returns><see langword="true"/> if something was running.</returns>
    bool Cancel();
}

/// <summary>Thread-safe <see cref="IFocusTimer"/> driven by a <see cref="TimeProvider"/>.</summary>
public sealed class FocusTimer : IFocusTimer, IDisposable
{
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private FocusPhase _phase = FocusPhase.Idle;
    private TimeSpan _duration;
    private TimeSpan _breakLength;
    private DateTimeOffset _startedAt;
    private DateTimeOffset _endsAt;
    private TimeSpan _pausedRemaining;
    private bool _paused;
    private ITimer? _timer;

    /// <summary>Initializes a new instance of the <see cref="FocusTimer"/> class.</summary>
    /// <param name="time">Clock.</param>
    public FocusTimer(TimeProvider time) => _time = time;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public event EventHandler<FocusCompletion>? Completed;

    /// <inheritdoc />
    public FocusSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                if (_phase == FocusPhase.Idle)
                {
                    return FocusSnapshot.Idle;
                }

                var remaining = _paused ? _pausedRemaining : _endsAt - _time.GetUtcNow();
                return new FocusSnapshot(_phase, _paused, remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining, _duration);
            }
        }
    }

    /// <inheritdoc />
    public void StartFocus(TimeSpan length, TimeSpan breakLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(length, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(breakLength, TimeSpan.Zero);
        lock (_gate)
        {
            _breakLength = breakLength;
            Begin(FocusPhase.Focus, length);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public bool Pause()
    {
        lock (_gate)
        {
            if (_phase == FocusPhase.Idle || _paused)
            {
                return false;
            }

            _pausedRemaining = _endsAt - _time.GetUtcNow();
            _paused = true;
            DisposeTimer();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <inheritdoc />
    public bool Unpause()
    {
        lock (_gate)
        {
            if (_phase == FocusPhase.Idle || !_paused)
            {
                return false;
            }

            _paused = false;
            _endsAt = _time.GetUtcNow() + _pausedRemaining;
            Schedule(_pausedRemaining);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <inheritdoc />
    public bool Cancel()
    {
        lock (_gate)
        {
            if (_phase == FocusPhase.Idle)
            {
                return false;
            }

            _phase = FocusPhase.Idle;
            _paused = false;
            DisposeTimer();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            DisposeTimer();
        }
    }

    private void Begin(FocusPhase phase, TimeSpan length)
    {
        _phase = phase;
        _duration = length;
        _paused = false;
        _startedAt = _time.GetUtcNow();
        _endsAt = _startedAt + length;
        Schedule(length);
    }

    private void Schedule(TimeSpan due)
    {
        DisposeTimer();
        _timer = _time.CreateTimer(_ => OnDue(), null, due < TimeSpan.Zero ? TimeSpan.Zero : due, Timeout.InfiniteTimeSpan);
    }

    private void DisposeTimer()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void OnDue()
    {
        FocusCompletion completed;
        lock (_gate)
        {
            if (_phase == FocusPhase.Idle || _paused)
            {
                return;
            }

            var now = _time.GetUtcNow();
            if (now < _endsAt)
            {
                Schedule(_endsAt - now); // Fired early; wait for the rest.
                return;
            }

            var finished = _phase;
            var nextBreak = finished == FocusPhase.Focus ? _breakLength : TimeSpan.Zero;
            completed = new FocusCompletion(finished, _startedAt, now, _duration, nextBreak);
            if (nextBreak > TimeSpan.Zero)
            {
                Begin(FocusPhase.Break, nextBreak);
            }
            else
            {
                _phase = FocusPhase.Idle;
                DisposeTimer();
            }
        }

        Completed?.Invoke(this, completed);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
