using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>The line between two neighbouring places that a train uses, in its direction of travel.</summary>
/// <param name="Train">The train.</param>
/// <param name="IsOccupied">True where the train is; false for line cleared for it ahead.</param>
/// <param name="From">The place the train comes from.</param>
/// <param name="To">The place the train goes to.</param>
public sealed record LineTrackUse(Train Train, bool IsOccupied, OperationPlace From, OperationPlace To) : TrackUse(Train, IsOccupied)
{
    /// <summary>True when the train uses the other track of double track than the one for its direction.</summary>
    public bool IsOnOtherTrack { get; init; }
}
