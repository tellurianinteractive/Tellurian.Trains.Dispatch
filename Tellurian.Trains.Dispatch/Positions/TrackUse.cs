using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>
/// A piece of track a train uses: a track of a place (<see cref="StationTrackUse"/>), or the line between two
/// neighbouring places (<see cref="LineTrackUse"/>). See <see cref="TrainPositionExtensions"/>.
/// </summary>
/// <param name="Train">The train.</param>
/// <param name="IsOccupied">True where the train is, or is on its way into; false for track cleared for it ahead.</param>
public closed record TrackUse(Train Train, bool IsOccupied);
