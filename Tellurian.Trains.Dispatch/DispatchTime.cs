namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The time for dispatching: takes what a clock pushes (<see cref="ITime"/>) and keeps the latest (<see cref="IClock"/>).
/// Thread-safe. Register one instance as both services.
/// </summary>
public sealed class DispatchTime : ITime, IClock
{
    private readonly Lock _lock = new();
    private ClockReading _reading = ClockReading.None;

    /// <inheritdoc/>
    public ClockReading Reading
    {
        get { lock (_lock) return _reading; }
    }

    /// <inheritdoc/>
    public event Action<ClockReading>? ReadingChanged;

    /// <inheritdoc/>
    public void Changed(ClockTime time) => Update(reading => reading with { Time = time });

    /// <inheritdoc/>
    public void StateChanged(ClockState state) => Update(reading => reading with { State = state });

    /// <inheritdoc/>
    public void Unknown() => Update(reading => reading with { Time = null });

    private void Update(Func<ClockReading, ClockReading> change)
    {
        ClockReading changed;
        lock (_lock)
        {
            changed = change(_reading);
            if (changed == _reading) return;
            _reading = changed;
        }
        ReadingChanged?.Invoke(changed);
    }
}
