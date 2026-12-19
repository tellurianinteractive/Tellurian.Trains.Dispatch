using Tellurian.Trains.Dispatch.Layout;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>A train standing at a place: where it starts, where it last arrived, or at its final destination.</summary>
public sealed record TrainAtPlace : TrainPosition
{
    /// <summary>The place.</summary>
    public required OperationPlace Place { get; init; }

    /// <summary>
    /// The place the train comes to next, while it is on its way: standing at a place along its run, or running through
    /// it. Null where it starts, before it has left, and at its final destination.
    /// </summary>
    public OperationPlace? Next { get; init; }
}
