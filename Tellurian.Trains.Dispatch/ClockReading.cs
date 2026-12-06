namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The latest from the clock: its time and what it is doing.
/// </summary>
/// <param name="Time">
/// The clock time, see <see cref="ITime.Changed"/>: days are the operating day (0 when the clock does not use days),
/// the rest the time of day. Null when not known.
/// </param>
/// <param name="State">What the clock is doing.</param>
public sealed record ClockReading(TimeSpan? Time, ClockState State)
{
    /// <summary>Before the clock has reported anything.</summary>
    public static ClockReading None { get; } = new(null, ClockState.NotStarted);

    /// <summary>
    /// True while the clock's time is running and known: a clock that cannot be reached is not shown as running,
    /// whatever it was doing when it was last heard from.
    /// </summary>
    public bool IsRunning => State == ClockState.Running && Time is not null;
}
