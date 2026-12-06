namespace Tellurian.Trains.Dispatch;

/// <summary>
/// What kind of day a clock gives with its time.
/// </summary>
public enum ClockDayKind
{
    /// <summary>The clock does not use days.</summary>
    None,

    /// <summary>The clock counts sessions: 1, 2, 3 and so on, one more after each midnight.</summary>
    Session,

    /// <summary>The clock gives the weekday.</summary>
    Weekday,
}
