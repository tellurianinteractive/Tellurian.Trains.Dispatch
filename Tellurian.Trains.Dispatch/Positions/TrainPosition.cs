using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>
/// Where an active train is, as far as dispatching tells: at a place (<see cref="TrainAtPlace"/>), or on the line
/// between two places (<see cref="TrainBetweenPlaces"/>). See <see cref="TrainPositionExtensions"/>.
/// </summary>
public closed record TrainPosition
{
    /// <summary>The train.</summary>
    public required Train Train { get; init; }

    /// <summary>Where the train ends its run.</summary>
    public required Layout.OperationPlace Destination { get; init; }

    /// <summary>
    /// How late the train is: to arrive when on the line, to leave when at a place, and as it arrived at its final
    /// destination. Negative when it is early; null when it is not known.
    /// </summary>
    public TimeSpan? Delay { get; init; }
}
