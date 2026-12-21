namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// SSE event types for real-time updates.
/// </summary>
public static class DispatchEventTypes
{
    public const string DispatchStateChanged = "DispatchStateChanged";
    public const string TrainStateChanged = "TrainStateChanged";
    public const string ControlPointPassed = "ControlPointPassed";
    public const string TrackChanged = "TrackChanged";
    public const string TrainSectionCleared = "TrainSectionCleared";
    public const string ClockChanged = "ClockChanged";
    public const string DispatcherChanged = "DispatcherChanged";
    public const string LineAgreementChanged = "LineAgreementChanged";
}

/// <summary>
/// Base record for SSE events. All events include timestamp and affected dispatchers.
/// </summary>
public record DispatchEvent
{
    /// <summary>
    /// The type of event (used as SSE event type).
    /// </summary>
    public required string EventType { get; init; }

    /// <summary>
    /// When the event occurred.
    /// </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>
    /// ID of the train section that changed.
    /// </summary>
    public required int TrainSectionId { get; init; }

    /// <summary>
    /// Train identity (e.g., "SJ IC 456").
    /// </summary>
    public required string Train { get; init; }

    /// <summary>
    /// The action that was performed.
    /// </summary>
    public required string Action { get; init; }

    /// <summary>
    /// IDs of dispatchers affected by this event.
    /// Used for client-side filtering.
    /// </summary>
    public required IReadOnlyList<int> AffectedDispatcherIds { get; init; }
}

/// <summary>
/// Event for dispatch state changes (Request, Accept, Depart, Arrive, etc.).
/// </summary>
public record DispatchStateChangedEvent : DispatchEvent
{
    /// <summary>
    /// The previous dispatch state.
    /// </summary>
    public required string PreviousState { get; init; }

    /// <summary>
    /// The new dispatch state.
    /// </summary>
    public required string NewState { get; init; }
}

/// <summary>
/// Event for train state changes (Manned, Running, Canceled, etc.).
/// </summary>
public record TrainStateChangedEvent : DispatchEvent
{
    /// <summary>
    /// The previous train state.
    /// </summary>
    public required string PreviousState { get; init; }

    /// <summary>
    /// The new train state.
    /// </summary>
    public required string NewState { get; init; }
}

/// <summary>
/// Event for a new clock time or state, for every dispatcher (<see cref="DispatchEvent.AffectedDispatcherIds"/> is
/// empty): which trains are delayed or ahead follows the time. It concerns no train section: TrainSectionId is 0.
/// </summary>
public record ClockChangedEvent : DispatchEvent
{
    /// <summary>
    /// The clock's operating day (session), time and state.
    /// </summary>
    public required ClockData Clock { get; init; }
}

/// <summary>
/// Event for a station set to be dispatched by phone, or with a tablet again, for every dispatcher
/// (<see cref="DispatchEvent.AffectedDispatcherIds"/> is empty): who does what on the lines to it follows. It concerns
/// no train section: TrainSectionId is 0.
/// </summary>
public record DispatcherChangedEvent : DispatchEvent
{
    /// <summary>
    /// The id of the station's dispatcher.
    /// </summary>
    public required int DispatcherId { get; init; }

    /// <summary>
    /// True when the station is now dispatched by phone.
    /// </summary>
    public required bool IsDispatchedByPhone { get; init; }
}

/// <summary>
/// Event for a change of whether trains depart without a request on the line between two stations, for the dispatchers at
/// both ends. It concerns no train section: TrainSectionId is 0.
/// </summary>
public record LineAgreementChangedEvent : DispatchEvent
{
    /// <summary>
    /// The id of the dispatcher who changed it.
    /// </summary>
    public required int DispatcherId { get; init; }

    /// <summary>
    /// The id of the dispatcher at the other end of the line.
    /// </summary>
    public required int NeighbourId { get; init; }

    /// <summary>
    /// True when trains now depart without a request.
    /// </summary>
    public required bool IsAgreed { get; init; }
}

/// <summary>
/// Event for train passing a signal-controlled place.
/// </summary>
public record ControlPointPassedEvent : DispatchEvent
{
    /// <summary>
    /// Name of the control point that was passed.
    /// </summary>
    public required string ControlPointName { get; init; }

    /// <summary>
    /// New track stretch index after passing.
    /// </summary>
    public required int NewTrackStretchIndex { get; init; }
}

/// <summary>
/// Event for a train given another track at a station.
/// </summary>
public record TrackChangedEvent : DispatchEvent
{
    /// <summary>
    /// True for the departure from the station, false for the arrival at it.
    /// </summary>
    public required bool IsDeparture { get; init; }

    /// <summary>
    /// The number of the new track.
    /// </summary>
    public required string Track { get; init; }
}
