using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>A train standing at a place: where it starts, where it last arrived, or at its final destination.</summary>
public sealed record TrainAtPlace : TrainPosition
{
    /// <summary>The place.</summary>
    public required OperationPlace Place { get; init; }

    /// <summary>
    /// The place the train comes to next; null at its final destination.
    /// </summary>
    public OperationPlace? Next { get; init; }

    /// <summary>The place the train came from, the one before this; null where it starts.</summary>
    public OperationPlace? Previous { get; init; }

    /// <summary>The track the train is on; null when it is not known, as at a place it is not dispatched at.</summary>
    public StationTrack? Track { get; init; }
}
