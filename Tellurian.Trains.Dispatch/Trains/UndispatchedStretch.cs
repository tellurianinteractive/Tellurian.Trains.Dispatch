using Tellurian.Trains.Dispatch.Layout;

namespace Tellurian.Trains.Dispatch.Trains;

/// <summary>
/// A part of a train's run between two neighbouring places that no dispatcher clears, before the first or after the last
/// place it is dispatched at, such as on a branch beyond a junction where the driver works the points.
/// </summary>
/// <param name="From">The place the train comes from.</param>
/// <param name="FromTrack">Its track there.</param>
/// <param name="To">The place the train goes to.</param>
/// <param name="ToTrack">Its track there.</param>
/// <param name="Departure">The scheduled departure, as the times of the train's calls.</param>
/// <param name="Arrival">The scheduled arrival, as the times of the train's calls.</param>
public sealed record UndispatchedStretch(
    OperationPlace From, StationTrack FromTrack, OperationPlace To, StationTrack ToTrack, TimeSpan Departure, TimeSpan Arrival);
