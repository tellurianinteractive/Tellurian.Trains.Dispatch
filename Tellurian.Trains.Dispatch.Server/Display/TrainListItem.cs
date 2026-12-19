using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Display;

// A train section in a station's list, as an arrival or a departure.
// IsArrival: True when the section is one of the station's arrivals, false for a departure.
// StationSignature: The signature of the station whose list it is in.
public sealed record TrainListItem(TrainSectionData Section, bool IsArrival, string StationSignature)
{
    private const string PlannedTrain = "Planned";
    private const string NotRequested = "None";

    // The scheduled time in the list: the arrival time for an arrival, the departure time for a departure.
    public string Time => IsArrival ? Section.ScheduledArrival : Section.ScheduledDeparture;

    // The track at the station, or null when the train does not arrive at or depart from the station itself.
    public string? Track =>
        IsArrival
            ? Section.To == StationSignature ? Section.ArrivalTrack : null
            : Section.From == StationSignature ? Section.DepartureTrack : null;

    // The tracks the train can be given there; empty when its track is not told, or cannot be changed.
    public IReadOnlyList<TrackChoiceData> Tracks => Track is null ? [] : IsArrival ? Section.ArrivalTracks : Section.DepartureTracks;

    // Where the train comes from (an arrival) or runs to (a departure) in this section.
    public PlaceData? OtherEnd => (IsArrival ? Section.FromPlace : Section.ToPlace) ?? Section.Neighbour;

    // Where the train starts its run (an arrival) or its final destination (a departure); else where it comes from or
    // runs to in this section.
    public PlaceData? Terminus => (IsArrival ? Section.TrainOrigin : Section.TrainDestination) ?? OtherEnd;

    // Where the train comes from or runs to in this section, when that is not where it starts or ends: a train from
    // Gårdsjö to Nättelund runs via Rotebro. Null otherwise.
    public PlaceData? Via => OtherEnd is { } otherEnd && otherEnd.Signature != Terminus?.Signature ? otherEnd : null;

    // Where the train ends (an arrival) or starts (a departure), when that is not the station itself: a train from Rise
    // to Tremetsrud is among Spiten's arrivals, but never comes to Spiten. Null when it does.
    public PlaceData? Elsewhere =>
        IsArrival
            ? Section.To != StationSignature ? Section.ToPlace : null
            : Section.From != StationSignature ? Section.FromPlace : null;

    // The dispatcher the train is cleared with, when that is not where it comes from or runs to: a train from Rise to
    // Tremetsrud is cleared with Spiten. Null otherwise.
    public PlaceData? ClearedWith =>
        Section.Neighbour is { } neighbour && neighbour.Signature != OtherEnd?.Signature && !IsClearedInternally ? neighbour : null;

    // True when the station's dispatcher clears the train alone, at both ends: Fullerup works the line to Industri syd.
    public bool IsClearedInternally => Section.Neighbour?.Signature == StationSignature;

    // True when the train is not manned yet and nothing is done in the section: shown as not manned, rather than as
    // not requested and planned.
    public bool IsNotManned => Section.TrainState == PlannedTrain && Section.State == NotRequested;

    // The order among the station's arrivals and departures.
    public int Sequence => Section.Sequence ?? int.MaxValue;
}
