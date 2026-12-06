namespace Tellurian.Trains.Dispatch;

/// <summary>
/// What the clock is doing, with the names the Tellurian Fastclock uses.
/// </summary>
public enum ClockState
{
    /// <summary>Configured but never started.</summary>
    NotStarted,

    /// <summary>The time is running.</summary>
    Running,

    /// <summary>Stopped by a user or an administrator.</summary>
    Stopped,

    /// <summary>A scheduled pause in real time.</summary>
    Paused,

    /// <summary>A break at a preset game time.</summary>
    Break,

    /// <summary>The time has reached the end of the session.</summary>
    Completed,
}
