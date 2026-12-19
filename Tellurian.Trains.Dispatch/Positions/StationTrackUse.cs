using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>A track of a place that a train uses.</summary>
/// <param name="Train">The train.</param>
/// <param name="IsOccupied">True where the train is; false for a track cleared for it.</param>
/// <param name="Place">The place.</param>
/// <param name="Track">The track.</param>
public sealed record StationTrackUse(Train Train, bool IsOccupied, OperationPlace Place, StationTrack Track) : TrackUse(Train, IsOccupied)
{
    /// <summary>The place the train comes to next after this one; null at its final destination.</summary>
    public OperationPlace? Next { get; init; }

    /// <summary>The place the train comes from, the one before this; null where it starts.</summary>
    public OperationPlace? Previous { get; init; }
}
