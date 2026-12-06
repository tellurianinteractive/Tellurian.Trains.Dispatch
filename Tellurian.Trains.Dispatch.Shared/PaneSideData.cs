namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// The panes on one side of a station, as a viewer sees them from left to right: the directions or neighbours whose
/// lines leave the station on that side.
/// </summary>
public sealed record PaneSideData
{
    /// <summary>The side the lines leave from: Left, Up, Down, Right, or Unknown when the plan does not say.</summary>
    public required string Side { get; init; }

    /// <summary>The directions or neighbours on that side, from left to right.</summary>
    public required IReadOnlyList<PlaceData> Panes { get; init; }
}
