namespace Tellurian.Trains.Dispatch.Register;

/// <summary>
/// A train given another track at a station than it had. A train that goes on departs from the track it arrives at, so
/// that its departure is changed too.
/// </summary>
public sealed record TrackChangedEntry : TrainRegisterEntry
{
    /// <summary>The id of the train section that ends, or begins, at the station.</summary>
    public required int SectionId { get; init; }

    /// <summary>True when the train starts its run at the station, where the section begins; false where it arrives.</summary>
    public required bool IsAtDeparture { get; init; }

    /// <summary>The number of the new track.</summary>
    public required string Track { get; init; }

    /// <summary>The id of the dispatcher who changed it.</summary>
    public required int DispatcherId { get; init; }
}
