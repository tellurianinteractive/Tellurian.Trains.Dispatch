namespace Tellurian.Trains.Dispatch;

/// <summary>
/// Why the moment of operation cannot be decided from the clock; the errors of <see cref="Brokers.IBroker.OperatingTimeFrom"/>.
/// </summary>
public static class OperatingTimeErrors
{
    /// <summary>The clock's time is not known, so delayed trains and trains ahead cannot be told apart.</summary>
    public const string ClockTimeUnknown = "ClockTimeUnknown";

    /// <summary>
    /// The clock does not use days, but not all trains run every operating day or session, so which trains to show
    /// cannot be decided.
    /// </summary>
    public const string OperatingDayUnknown = "OperatingDayUnknown";
}
