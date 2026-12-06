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
    /// The clock time: <see cref="TimeSpan.Days"/> is the operating day or session, starting with 1, or 0 when the
    /// clock does not use days; the rest is the time of day. Day 2 at 07:43 is <c>2.07:43</c>.
    /// </param>
    void Changed(TimeSpan time);

    /// <summary>
    /// The clock starts, stops, pauses or the like.
    /// </summary>
    void StateChanged(ClockState state);

    /// <summary>
    /// The clock's time is not known, for example when the clock cannot be reached.
    /// </summary>
    void Unknown();
}
