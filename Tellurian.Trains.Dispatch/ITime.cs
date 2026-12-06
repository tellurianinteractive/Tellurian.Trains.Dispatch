namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The time as input to dispatching, independent of any particular clock: whatever clock is used pushes each new
/// time and state to it. A test can drive dispatching with it too. Read the result with <see cref="IClock"/>.
/// </summary>
public interface ITime
{
    /// <summary>
    /// The clock shows a new time.
    /// </summary>
    /// <param name="time">
    /// The time of day and the clock's day, which is a session number, a weekday, or none when the clock does not use
    /// days, such as <c>ClockTime.InSession(2, 07:43)</c> or <c>ClockTime.OnWeekday(Tuesday, 07:43)</c>.
    /// </param>
    void Changed(ClockTime time);

    /// <summary>
    /// The clock starts, stops, pauses or the like.
    /// </summary>
    void StateChanged(ClockState state);

    /// <summary>
    /// The clock's time is not known, for example when the clock cannot be reached.
    /// </summary>
    void Unknown();
}
