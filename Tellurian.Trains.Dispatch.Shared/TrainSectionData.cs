namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Represents a train section (movement between two stations) with its current state
/// and available actions. Used in dispatcher arrivals/departures lists.
/// </summary>
public record TrainSectionData
{
    /// <summary>
    /// Unique identifier for the train section.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// The train identity (e.g., "SJ IC 456").
    /// </summary>
    public required string Train { get; init; }

    /// <summary>
    /// The operating day (or session) the train runs on, starting with 1.
    /// A train running on several days is a separate train each day, with its own state.
    /// </summary>
    public int OperatingDay { get; init; } = 1;

    /// <summary>
    /// The identity of the driver duty that works the train from its start, to call when the driver is missing;
    /// null when not known.
    /// </summary>
    public string? DriverDuty { get; init; }

    /// <summary>
    /// Where the train starts its run, also beyond the places it is dispatched at; null when not known.
    /// </summary>
    public PlaceData? TrainOrigin { get; init; }

    /// <summary>
    /// Where the train ends its run, its final destination, also beyond the places it is dispatched at; null when not known.
    /// </summary>
    public PlaceData? TrainDestination { get; init; }

    /// <summary>
    /// How the section is cleared: Normal (between two dispatchers), Leaving or Entering (the train ends/starts or
    /// leaves/joins the line at a place along it without a dispatcher, cleared between the dispatchers at both ends),
    /// OneDispatcherOutbound or OneDispatcherInbound (cleared by one dispatcher, such as to or from a branch), or
    /// TrainController (cleared by a train controller alone, between two locations they work).
    /// </summary>
    public string Kind { get; init; } = "Normal";

    /// <summary>
    /// The operational state of the train (Planned, Manned, Running, etc.).
    /// </summary>
    public required string TrainState { get; init; }

    /// <summary>
    /// The dispatch state (None, Requested, Accepted, Departed, etc.).
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// The departure station signature.
    /// </summary>
    public required string From { get; init; }

    /// <summary>
    /// The arrival station signature.
    /// </summary>
    public required string To { get; init; }

    /// <summary>
    /// The track at the departure station.
    /// </summary>
    public required string DepartureTrack { get; init; }

    /// <summary>
    /// The track at the arrival station.
    /// </summary>
    public required string ArrivalTrack { get; init; }

    /// <summary>
    /// Scheduled departure time (HH:mm format).
    /// </summary>
    public required string ScheduledDeparture { get; init; }

    /// <summary>
    /// Scheduled arrival time (HH:mm format).
    /// </summary>
    public required string ScheduledArrival { get; init; }

    /// <summary>
    /// Current track stretch index (0-based). Indicates train progress along the route.
    /// </summary>
    public required int CurrentTrackStretch { get; init; }

    /// <summary>
    /// Total number of track stretches to traverse.
    /// </summary>
    public required int TotalTrackStretches { get; init; }

    /// <summary>
    /// In a dispatcher's lists, the other end of the section seen from the dispatcher's station: the station of the
    /// dispatcher at the other end, or the place the train runs to or comes from where that end has no dispatcher.
    /// Null outside a dispatcher's lists.
    /// </summary>
    public PlaceData? Neighbour { get; init; }

    /// <summary>
    /// The place the train departs from in this section, the one <see cref="From"/> is the signature of.
    /// </summary>
    public PlaceData? FromPlace { get; init; }

    /// <summary>
    /// The place the train arrives at in this section, the one <see cref="To"/> is the signature of. It differs from
    /// the <see cref="Neighbour"/> when the train ends at a place along the line without a dispatcher: a train from Rise
    /// to Tremetsrud runs to Tremetsrud, and is cleared with Spiten.
    /// </summary>
    public PlaceData? ToPlace { get; init; }

    /// <summary>
    /// Where a running train last departed from, when it has not yet departed in this section: shown instead of its
    /// train state ("Departed from Skovborg"). Null otherwise.
    /// </summary>
    public PlaceData? DepartedFrom { get; init; }

    /// <summary>
    /// In a dispatcher's lists, the direction the train runs in at the dispatcher's station: the place next to the
    /// station on the line out of it. Trains to different dispatchers over a shared stretch have the same direction.
    /// Null outside a dispatcher's lists.
    /// </summary>
    public PlaceData? Direction { get; init; }

    /// <summary>
    /// In a dispatcher's lists, true when the train is delayed: its scheduled time at the station has passed and it
    /// is still to be dispatched. Null outside a dispatcher's lists.
    /// </summary>
    public bool? IsDelayed { get; init; }

    /// <summary>
    /// In a dispatcher's lists, how many whole minutes late the train arrives at or departs from the dispatcher's station,
    /// negative when it is early and 0 when it is on time: as it was marked arrived or departed, or as expected from how late
    /// it is now. Null when it is not known yet, and outside a dispatcher's lists.
    /// </summary>
    public int? DelayMinutes { get; init; }

    /// <summary>
    /// In a dispatcher's lists, the order of the section among all the dispatcher's arrivals and departures,
    /// by scheduled time at the station within the operating day, starting with 1. Null outside a dispatcher's lists.
    /// </summary>
    public int? Sequence { get; init; }

    /// <summary>
    /// True when a station at an end of the section is dispatched by phone, without a tablet: the dispatcher at the
    /// other end does its part, after a call.
    /// </summary>
    public bool IsByPhone { get; init; }

    /// <summary>
    /// True when the train is still to depart and is not requested, since the dispatchers at both ends have agreed that
    /// trains depart without a request (<see cref="DispatcherData.LineAgreements"/>). Always false outside a dispatcher's lists.
    /// </summary>
    public bool IsWithoutRequest { get; init; }

    /// <summary>
    /// True when the train is let go by phone from a location a train controller works: the driver asks the
    /// controller, who gives the go, whether by accepting or by marking the train as departed.
    /// </summary>
    public bool IsGoByPhone { get; init; }

    /// <summary>
    /// On double track, the other track than the one for the train's direction: Left or Right, as the train goes. Null on
    /// single track.
    /// </summary>
    public string? OtherTrack { get; init; }

    /// <summary>True when the train is requested on the <see cref="OtherTrack"/>.</summary>
    public bool IsOnOtherTrack { get; init; }

    /// <summary>
    /// In a dispatcher's lists, the train that has the track of the line, when this one cannot be requested for it; null
    /// when it can, or when it is not for the dispatcher to request it now.
    /// </summary>
    public string? LineTakenBy { get; init; }

    /// <summary>
    /// In a dispatcher's lists, the tracks the dispatcher can have the train arrive at, the present one included; empty when
    /// it cannot be changed. A changed arrival also changes the departure, unless that has been changed on its own.
    /// </summary>
    public IReadOnlyList<TrackChoiceData> ArrivalTracks { get; init; } = [];

    /// <summary>
    /// In a dispatcher's lists, the tracks the dispatcher can have the train depart from, the present one included; empty
    /// when it cannot be changed.
    /// </summary>
    public IReadOnlyList<TrackChoiceData> DepartureTracks { get; init; } = [];

    /// <summary>
    /// Available actions for this train section. HATEOAS links - clients follow hrefs.
    /// </summary>
    public required IReadOnlyList<ActionData> Actions { get; init; }
}
