namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The clock as dispatching sees it: the latest time and state pushed through <see cref="ITime"/>.
/// </summary>
public interface IClock
{
    /// <summary>
    /// The latest time and state.
    /// </summary>
    ClockReading Reading { get; }

    /// <summary>
    /// Raised when <see cref="Reading"/> changes, with the new reading.
    /// </summary>
    event Action<ClockReading>? ReadingChanged;
}
