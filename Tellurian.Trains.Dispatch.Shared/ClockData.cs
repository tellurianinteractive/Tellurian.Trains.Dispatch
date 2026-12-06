namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// The clock as dispatching sees it: its operating day (session), time of day and state.
/// </summary>
public sealed record ClockData
{
    /// <summary>
    /// The clock's operating day or session, starting with 1, or 0 when the clock does not use days.
    /// </summary>
    public int OperatingDay { get; init; }

    /// <summary>
    /// The time of day (HH:mm), or null when the clock's time is not known.
    /// </summary>
    public string? Time { get; init; }

    /// <summary>
    /// What the clock is doing: NotStarted, Running, Stopped, Paused, Break or Completed.
    /// </summary>
    public string State { get; init; } = "NotStarted";

    /// <summary>
    /// True while the clock's time is running.
    /// </summary>
    public bool IsRunning { get; init; }
}
