namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The day a clock gives with its time: a session number, a weekday, or none when the clock does not use days.
/// </summary>
public sealed record ClockDay
{
    private ClockDay(ClockDayKind kind, int number)
    {
        Kind = kind;
        Number = number;
    }

    /// <summary>Of a clock that does not use days.</summary>
    public static ClockDay None { get; } = new(ClockDayKind.None, 0);

    /// <summary>What kind of day it is.</summary>
    public ClockDayKind Kind { get; }

    /// <summary>The session number, or the weekday as <see cref="System.DayOfWeek"/> (Sunday 0); 0 for none.</summary>
    public int Number { get; }

    /// <summary>The session number, when the clock counts sessions.</summary>
    public int? SessionNumber => Kind == ClockDayKind.Session ? Number : null;

    /// <summary>The weekday, when the clock gives weekdays.</summary>
    public DayOfWeek? Weekday => Kind == ClockDayKind.Weekday ? (DayOfWeek)Number : null;

    /// <summary>A session of a clock that counts sessions.</summary>
    /// <param name="number">The session number, 1 or more.</param>
    public static ClockDay OfSession(int number) =>
        number >= 1 ? new(ClockDayKind.Session, number) : throw new ArgumentOutOfRangeException(nameof(number), number, "A session number is 1 or more.");

    /// <summary>A weekday of a clock that gives weekdays.</summary>
    public static ClockDay OfWeekday(DayOfWeek weekday) =>
        Enum.IsDefined(weekday) ? new(ClockDayKind.Weekday, (int)weekday) : throw new ArgumentOutOfRangeException(nameof(weekday), weekday, "Not a weekday.");

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        ClockDayKind.Session => $"Session {Number}",
        ClockDayKind.Weekday => $"{(DayOfWeek)Number}",
        _ => "No day",
    };
}
