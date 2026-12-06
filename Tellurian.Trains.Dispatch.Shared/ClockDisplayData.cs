namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>The clock as the GUI shows it.</summary>
public sealed record ClockDisplayData
{
    /// <summary>
    /// The clock's day: its session ("Dag 2") or short weekday ("Ti"), or null when the clock has no days. Shown before
    /// the time as "Dag 2: 12:40" or "Ti: 12:40".
    /// </summary>
    public string? Day { get; init; }

    /// <summary>The time, hh:mm.</summary>
    public required string Time { get; init; }

    /// <summary>The clock's state in words, for the tooltip and screen readers.</summary>
    public required string State { get; init; }

    /// <summary>True while the clock's time is running.</summary>
    public bool IsRunning { get; init; }
}
