namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The trains a dispatcher is shown: arrivals and departures, each in the order of their scheduled time at the station.
/// </summary>
/// <param name="Arrivals">The sections the dispatcher has among its arrivals.</param>
/// <param name="Departures">The sections the dispatcher has among its departures.</param>
public sealed record StationTrains(IReadOnlyList<TrainSection> Arrivals, IReadOnlyList<TrainSection> Departures)
{
    /// <summary>No trains.</summary>
    public static StationTrains None { get; } = new([], []);
}
