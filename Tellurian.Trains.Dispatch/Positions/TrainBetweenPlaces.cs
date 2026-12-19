using Tellurian.Trains.Dispatch.Layout;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>
/// A train on the line between two places where dispatchers mark it: where it departed or the last signal it passed,
/// and the next signal a dispatcher controls or where it arrives.
/// </summary>
public sealed record TrainBetweenPlaces : TrainPosition
{
    /// <summary>
    /// The places from the one the train last left or passed to the one it comes to next, both included, in the order of
    /// travel: between them are only places no dispatcher marks, such as industrial areas.
    /// </summary>
    public required IReadOnlyList<OperationPlace> Route { get; init; }

    /// <summary>The place the train last left or passed.</summary>
    public OperationPlace From => Route[0];

    /// <summary>The place the train comes to next.</summary>
    public OperationPlace To => Route[^1];
}
