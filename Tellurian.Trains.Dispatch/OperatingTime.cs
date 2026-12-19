using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// A moment of operation: the operating day (session) and the fast clock time of day.
/// Together they decide which trains are delayed and which are ahead.
/// </summary>
/// <param name="OperatingDay">The operating day or session, starting with 1; see <see cref="Trains.Train.OperatingDay"/>.</param>
/// <param name="TimeOfDay">The fast clock time of day.</param>
public sealed record OperatingTime(int OperatingDay, TimeSpan TimeOfDay)
{
    /// <summary>
    /// The moment in the whole period of operating days, comparable with scheduled times placed there,
    /// see <see cref="TrainSectionExtensions"/>.
    /// </summary>
    /// <param name="dayStart">The fast clock time each operating day starts at.</param>
    public TimeSpan InPeriod(TimeSpan dayStart) =>
        TimeOfDay.InOperatingDayStartingAt(dayStart) + TimeSpan.FromDays(OperatingDay - 1);

    /// <summary>
    /// The moment of operation of a clock reading. The clock's day changes at midnight, the operating day at
    /// <paramref name="dayStart"/>: a time before it belongs to the night of the previous operating day
    /// (day 0 before the first operating day has begun).
    /// </summary>
    /// <param name="clockDay">The clock's day or session, starting with 1.</param>
    /// <param name="timeOfDay">The clock's time of day.</param>
    /// <param name="dayStart">The fast clock time each operating day starts at.</param>
    public static OperatingTime FromClock(int clockDay, TimeSpan timeOfDay, TimeSpan dayStart) =>
        new(timeOfDay < dayStart ? clockDay - 1 : clockDay, timeOfDay);

    /// <summary>
    /// What a clock with sessions shows at this moment, the reverse of <see cref="FromClock"/>: before
    /// <paramref name="dayStart"/> it is in the night after the operating day, when the clock's day has changed.
    /// </summary>
    /// <param name="dayStart">The fast clock time each operating day starts at.</param>
    public ClockTime ToClockTime(TimeSpan dayStart) =>
        ClockTime.InSession(TimeOfDay < dayStart ? OperatingDay + 1 : OperatingDay, TimeOfDay);
}
