using Tellurian.Trains.Dispatch.Layout;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The lines on one side of a station, by the places they are named after, in the order a viewer sees them from left
/// to right; see <see cref="StationDirections.SidesOf"/>.
/// </summary>
/// <param name="Side">The side the lines leave the station from.</param>
/// <param name="Places">The directions or neighbours on that side, from left to right.</param>
public sealed record StationSide(ExitSide Side, IReadOnlyList<OperationPlace> Places);
