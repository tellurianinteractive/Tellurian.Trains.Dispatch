namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Represents a station dispatcher with links to detailed views.
/// Used in the /dispatchers list endpoint.
/// </summary>
public record DispatcherSummaryData
{
    /// <summary>
    /// Unique identifier for the dispatcher.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Station signature (e.g., "A", "Stc").
    /// </summary>
    public required string Signature { get; init; }

    /// <summary>
    /// Full station name.
    /// </summary>
    public required string StationName { get; init; }

    /// <summary>
    /// HATEOAS link to the dispatcher's detailed view.
    /// </summary>
    public required string Href { get; init; }

    /// <summary>
    /// HATEOAS link to the station's page, laid out and worded in the station's language.
    /// </summary>
    public required string Display { get; init; }

    /// <summary>
    /// True when the station has no tablet and is dispatched by phone: the neighbouring stations do its part.
    /// </summary>
    public bool IsDispatchedByPhone { get; init; }

    /// <summary>
    /// HATEOAS link to set whether the station is dispatched by phone: POST to set it, DELETE to dispatch with a
    /// tablet again.
    /// </summary>
    public required string ByPhone { get; init; }
}

/// <summary>
/// Represents a station dispatcher with full details including arrivals and departures.
/// Used in the /dispatchers/{id} endpoint.
/// </summary>
public record DispatcherData
{
    /// <summary>
    /// Unique identifier for the dispatcher.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Station signature (e.g., "A", "Stc").
    /// </summary>
    public required string Signature { get; init; }

    /// <summary>
    /// Full station name.
    /// </summary>
    public required string StationName { get; init; }

    /// <summary>
    /// Preferred language for localization (e.g., "en", "sv", "de").
    /// </summary>
    public string? PreferredLanguage { get; init; }

    /// <summary>
    /// HATEOAS link to this resource.
    /// </summary>
    public required string Self { get; init; }

    /// <summary>
    /// HATEOAS link to the SSE events stream for this dispatcher.
    /// </summary>
    public required string Events { get; init; }

    /// <summary>
    /// True when the station has no tablet and is dispatched by phone: the neighbouring stations do its part, and
    /// its own lists have nothing to do.
    /// </summary>
    public bool IsDispatchedByPhone { get; init; }

    /// <summary>
    /// The clock the lists are for: its operating day (session), time and state.
    /// </summary>
    public ClockData Clock { get; init; } = new();

    /// <summary>
    /// Why the lists could not be decided from the clock, or null. <c>OperatingDayUnknown</c>: the clock does not use
    /// days but not all trains run every day or session, so the lists are empty. <c>ClockTimeUnknown</c>: the clock's
    /// time is not known, so the lists hold the first trains and none is delayed.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// For panes per direction or neighbour, the panes laid out as a viewer sees them from left to right, by the sides
    /// of the station the lines leave from: left, up, down, right, and last unknown. Empty for one pane.
    /// </summary>
    public IReadOnlyList<PaneSideData> Sides { get; init; } = [];

    /// <summary>
    /// The double track lines where trains can depart without a request, if the dispatchers at both ends agree. Empty
    /// when there are none, or when the server is not set to allow it.
    /// </summary>
    public IReadOnlyList<LineAgreementData> LineAgreements { get; init; } = [];

    /// <summary>
    /// Train sections arriving at this station: every delayed one, and the next ones up to the limit.
    /// </summary>
    public required IReadOnlyList<TrainSectionData> Arrivals { get; init; }

    /// <summary>
    /// Train sections departing from this station.
    /// </summary>
    public required IReadOnlyList<TrainSectionData> Departures { get; init; }
}
