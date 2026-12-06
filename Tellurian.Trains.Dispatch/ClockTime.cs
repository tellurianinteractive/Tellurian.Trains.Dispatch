namespace Tellurian.Trains.Dispatch;

/// <summary>
/// A time a clock shows: its day, which says what kind of day it is, and the time of day.
/// </summary>
/// <param name="Day">The session, the weekday, or none.</param>
/// <param name="TimeOfDay">The time of day, from 00:00 up to 24:00.</param>
public sealed record ClockTime(ClockDay Day, TimeSpan TimeOfDay)
{
    /// <summary>A time in a session of a clock that counts sessions.</summary>
    public static ClockTime InSession(int session, TimeSpan timeOfDay) => new(ClockDay.OfSession(session), timeOfDay);

    /// <summary>A time on a weekday of a clock that gives weekdays.</summary>
    public static ClockTime OnWeekday(DayOfWeek weekday, TimeSpan timeOfDay) => new(ClockDay.OfWeekday(weekday), timeOfDay);

    /// <summary>A time of a clock that does not use days.</summary>
    public static ClockTime WithoutDay(TimeSpan timeOfDay) => new(ClockDay.None, timeOfDay);

    /// <inheritdoc/>
    public override string ToString() => $@"{Day} {TimeOfDay:hh\:mm}";
}
