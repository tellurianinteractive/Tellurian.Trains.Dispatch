namespace Tellurian.Trains.Dispatch.Server.Simulation;

// The simulator's clock: it only goes forward, a minute at a time, and can be paused. Its day changes at midnight, as a
// real clock's does. It pushes each new time and state to ITime, as every source of time.
internal sealed class SimulatorClock(ITime time)
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly Lock _lock = new();
    private int _session = 1;
    private TimeSpan _timeOfDay;

    public ClockState State { get; private set; } = ClockState.Stopped;

    // Runs from a moment of operation.
    public void RunFrom(OperatingTime start, TimeSpan dayStart)
    {
        var first = start.ToClockTime(dayStart);
        lock (_lock)
        {
            (_session, _timeOfDay) = (first.Day.SessionNumber ?? 1, first.TimeOfDay);
            State = ClockState.Running;
            time.Changed(first);
            time.StateChanged(State);
        }
    }

    // The next minute; nothing when it is paused.
    public void Tick()
    {
        lock (_lock)
        {
            if (State != ClockState.Running) return;
            _timeOfDay += Minute;
            if (_timeOfDay >= Day) (_session, _timeOfDay) = (_session + 1, _timeOfDay - Day);
            time.Changed(ClockTime.InSession(_session, _timeOfDay));
        }
    }

    public void PauseOrResume()
    {
        lock (_lock)
        {
            State = State == ClockState.Running ? ClockState.Stopped : ClockState.Running;
            time.StateChanged(State);
        }
    }
}
