namespace Tellurian.Trains.Dispatch;

/// <summary>
/// A clock stepped by hand, for trying out dispatching without a real clock: it pushes each new time and state to
/// <see cref="ITime"/>. Like a real clock, its day (session) changes at midnight.
/// </summary>
/// <param name="time">Where the clock's time and state are pushed.</param>
public sealed class ManualClock(ITime time)
{
    private static readonly TimeSpan Earliest = TimeSpan.FromDays(1);

    private readonly Lock _lock = new();
    private TimeSpan _dayStart;

    /// <summary>The clock time: days are the session, the rest the time of day.</summary>
    public TimeSpan Time { get; private set; } = Earliest;

    /// <summary>What the clock is doing.</summary>
    public ClockState State { get; private set; } = ClockState.Stopped;

    /// <summary>
    /// Sets the clock, stopped, to the start of the first session: day 1 at <paramref name="dayStart"/>.
    /// </summary>
    /// <param name="dayStart">The time of day each session starts at.</param>
    public void StartAt(TimeSpan dayStart) => StartAt(dayStart, Earliest + dayStart);

    /// <summary>
    /// Sets the clock, stopped, to a moment of operation: as after a restart, to where dispatching had come to.
    /// The clock's day changes at midnight, the operating day at <paramref name="dayStart"/>: a time before it is in the
    /// night after the operating day.
    /// </summary>
    /// <param name="dayStart">The time of day each session starts at.</param>
    /// <param name="resumeAt">The moment of operation; not before day 1 at 00:00.</param>
    public void StartAt(TimeSpan dayStart, OperatingTime resumeAt) =>
        StartAt(dayStart, TimeSpan.FromDays(resumeAt.TimeOfDay < dayStart ? resumeAt.OperatingDay + 1 : resumeAt.OperatingDay) + resumeAt.TimeOfDay);

    private void StartAt(TimeSpan dayStart, TimeSpan time)
    {
        lock (_lock)
        {
            _dayStart = dayStart;
            Time = time < Earliest ? Earliest : time;
            State = ClockState.Stopped;
        }
        Push(pushState: true);
    }

    /// <summary>Sets the clock back to the start of the first session.</summary>
    public void Reset() => StartAt(_dayStart);

    /// <summary>Moves the clock forward, or back for a negative step, but not before day 1 at 00:00.</summary>
    public void Step(TimeSpan by)
    {
        lock (_lock)
        {
            var stepped = Time + by;
            Time = stepped < Earliest ? Earliest : stepped;
        }
        Push(pushState: false);
    }

    /// <summary>Moves the clock to the start of the next session: the next time of day the sessions start at.</summary>
    public void NextSession()
    {
        lock (_lock)
        {
            var start = TimeSpan.FromDays(Time.Days) + _dayStart;
            Time = start > Time ? start : start + TimeSpan.FromDays(1);
        }
        Push(pushState: false);
    }

    /// <summary>Starts a stopped clock, or stops a running one.</summary>
    public void StartOrStop()
    {
        lock (_lock)
        {
            State = State == ClockState.Running ? ClockState.Stopped : ClockState.Running;
        }
        time.StateChanged(State);
    }

    private void Push(bool pushState)
    {
        time.Changed(ClockTime.InSession(Time.Days, Time - TimeSpan.FromDays(Time.Days)));
        if (pushState) time.StateChanged(State);
    }
}
