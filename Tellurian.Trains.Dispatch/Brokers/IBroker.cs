using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Brokers;

/// <summary>
/// Central coordinator for train dispatch operations.
/// </summary>
public interface IBroker
{
    /// <summary>
    /// Gets the fast clock time the schedule's operating day starts at.
    /// Arrivals and departures are ordered by time within the operating day.
    /// </summary>
    TimeSpan ScheduleStartTime { get; }

    /// <summary>
    /// Gets all train sections managed by this broker.
    /// Used by state providers for state restoration.
    /// </summary>
    IEnumerable<TrainSection> TrainSections { get; }

    /// <summary>
    /// Gets the sections the dispatcher has among its arrivals, ordered by scheduled arrival within the operating day.
    /// </summary>
    IEnumerable<TrainSection> GetArrivalsFor(IDispatcher dispatcher, int maxItems);

    /// <summary>
    /// Gets the sections the dispatcher has among its departures, ordered by scheduled departure within the operating day.
    /// </summary>
    IEnumerable<TrainSection> GetDeparturesFor(IDispatcher dispatcher, int maxItems);

    /// <summary>
    /// True when not all trains run every operating day or session, so which trains to show depends on the day.
    /// </summary>
    bool DependsOnOperatingDay { get; }

    /// <summary>
    /// The weekday of the first session or day, from the timetable; a clock giving weekdays tells the session with it.
    /// </summary>
    DayOfWeek FirstSessionWeekday { get; }

    /// <summary>
    /// Decides the moment of operation from a clock time (see <see cref="ITime.Changed"/>): its operating day
    /// (session) and time of day. A clock's session is the operating day; a clock's weekday is turned into it with
    /// <see cref="FirstSessionWeekday"/>, within one week. When the clock does not use days, the day matters only if
    /// <see cref="DependsOnOperatingDay"/>: otherwise every day has the same trains, and the earliest day with trains
    /// still to be dispatched is the one being worked.
    /// </summary>
    /// <param name="clockTime">The clock time, or null when it is not known.</param>
    /// <returns>The moment, or one of <see cref="OperatingTimeErrors"/>.</returns>
    Option<OperatingTime> OperatingTimeFrom(ClockTime? clockTime);

    /// <summary>
    /// Gets the trains a dispatcher is shown: every delayed arrival and departure (scheduled before <paramref name="now"/>
    /// and still to be dispatched), and the trains ahead, at most <paramref name="maxAhead"/> in each pane. A pane is a
    /// list the dispatcher sees, such as all trains, or the trains of one direction; arrivals and departures of a pane
    /// are counted together, in the order of their time at the station.
    /// </summary>
    /// <param name="dispatcher">The dispatcher.</param>
    /// <param name="now">The operating day and time, or null when the time is not known: then no train is delayed, and
    /// the trains ahead are the first ones.</param>
    /// <param name="maxAhead">The most trains ahead in each pane.</param>
    /// <param name="paneOf">The pane a section is shown in, as a key; null for one pane with all trains.</param>
    StationTrains GetCurrentTrainsFor(IDispatcher dispatcher, OperatingTime? now, int maxAhead, Func<TrainSection, object?>? paneOf = null);

    /// <summary>
    /// Gets the actions the dispatcher can take on the section now.
    /// </summary>
    IEnumerable<ActionContext> GetActionsFor(TrainSection section, IDispatcher dispatcher);

    IEnumerable<ActionContext> GetArrivalActionsFor(IDispatcher dispatcher, int maxItems);
    IEnumerable<ActionContext> GetDepartureActionsFor(IDispatcher dispatcher, int maxItems);
    IEnumerable<IDispatcher> GetDispatchers();

    /// <summary>
    /// Sets whether a station is dispatched by phone, its dispatcher having no tablet or computer (see
    /// <see cref="Trains.Station.IsDispatchedByPhone"/>), and records it, so that it is kept on a restart.
    /// </summary>
    /// <param name="dispatcherId">The id of the station's dispatcher.</param>
    /// <param name="isDispatchedByPhone">True when dispatched by phone, false when with a tablet.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The station, or a failure when there is no dispatcher with the id, or when the broker does not
    /// support it.</returns>
    Task<Option<Trains.Station>> SetDispatchedByPhoneAsync(int dispatcherId, bool isDispatchedByPhone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Option<Trains.Station>.Fail("Dispatching by phone is not supported."));
    Task InitAsync(bool isRestart, CancellationToken cancellationToken = default);
}
