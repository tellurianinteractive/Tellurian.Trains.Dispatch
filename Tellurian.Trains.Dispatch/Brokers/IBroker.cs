using Tellurian.Trains.Dispatch.Register;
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

    /// <summary>
    /// Sets whether a station is dispatched by phone, as <see cref="SetDispatchedByPhoneAsync(int, bool, CancellationToken)"/>,
    /// and enters it in the train register with the moment it was done.
    /// </summary>
    /// <param name="dispatcherId">The id of the station's dispatcher.</param>
    /// <param name="isDispatchedByPhone">True when dispatched by phone, false when with a tablet.</param>
    /// <param name="at">The moment of operation, or null when the clock's time is not known.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Option<Trains.Station>> SetDispatchedByPhoneAsync(int dispatcherId, bool isDispatchedByPhone, OperatingTime? at, CancellationToken cancellationToken = default) =>
        SetDispatchedByPhoneAsync(dispatcherId, isDispatchedByPhone, cancellationToken);

    /// <summary>
    /// True when the dispatchers at both ends of a double track line may agree that trains depart without a request.
    /// </summary>
    bool AllowsDepartureWithoutRequest => false;

    /// <summary>
    /// The lines from the dispatcher's station where trains can depart without a request, if both dispatchers agree, and
    /// how it is with each. Empty when it is not allowed (<see cref="AllowsDepartureWithoutRequest"/>).
    /// </summary>
    /// <param name="dispatcher">The dispatcher.</param>
    IReadOnlyList<LineAgreement> GetLineAgreementsFor(IDispatcher dispatcher) => [];

    /// <summary>
    /// True when the train is not requested in the section, since the dispatchers at both ends have agreed on it.
    /// </summary>
    /// <param name="section">The section.</param>
    bool DepartsWithoutRequest(TrainSection section) => false;

    /// <summary>
    /// Proposes, accepts, rejects or revokes that trains depart without a request on the line to a neighbour, and enters it
    /// in the <see cref="Register"/>.
    /// </summary>
    /// <param name="action">What to do, one of <see cref="LineAgreement.Actions"/>.</param>
    /// <param name="dispatcher">The dispatcher who does it.</param>
    /// <param name="neighbourId">The id of the station at the other end of the line.</param>
    /// <param name="at">The moment of operation, or null when the clock's time is not known.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How it is with the agreement after it, or the reason it could not be done.</returns>
    Task<Option<LineAgreement>> ExecuteAsync(LineAgreementAction action, IDispatcher dispatcher, int neighbourId, OperatingTime? at, CancellationToken cancellationToken = default) =>
        Task.FromResult(Option<LineAgreement>.Fail("Departing without a request is not supported."));

    /// <summary>
    /// The train register: every action done, station set to be dispatched by phone, track changed and line agreement, in
    /// the order they were done.
    /// </summary>
    IReadOnlyList<TrainRegisterEntry> Register => [];

    /// <summary>
    /// Gives a train another track at a station, and enters it in the <see cref="Register"/>. A train that goes on from
    /// the station departs from the track it arrives at, unless its departure is changed on its own.
    /// </summary>
    /// <param name="section">The section that ends at the station to change the arrival, or begins there to change the departure.</param>
    /// <param name="isAtDeparture">True for the station the section begins at, false for the one it ends at.</param>
    /// <param name="track">The new track, one of the station's.</param>
    /// <param name="dispatcher">The dispatcher who can change it, see <see cref="TrainSectionTrackExtensions"/>.</param>
    /// <param name="at">The operating day and time it is done at; null when not known.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Option<Trains.TrainStationCall>> ChangeTrackAsync(
        TrainSection section, bool isAtDeparture, Trains.StationTrack track, IDispatcher dispatcher, OperatingTime? at, CancellationToken cancellationToken = default) =>
        Task.FromResult(Option<Trains.TrainStationCall>.Fail("Changing tracks is not supported."));

    /// <summary>
    /// Executes an action, one the dispatcher can take now (see <see cref="GetActionsFor"/>), and enters it in the train
    /// register with the moment it was done. A departure and an arrival also get their time, which tells how late the
    /// train is (<see cref="TrainSectionExtensions"/>). With a <see cref="ITrainRegisterProvider"/>, the entry is
    /// recorded before the action is done, so a restart can replay it.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="at">The moment of operation, or null when the clock's time is not known.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The action done, or the reason it could not be.</returns>
    Task<Option<ActionContext>> ExecuteAsync(ActionContext action, OperatingTime? at, CancellationToken cancellationToken = default) =>
        Task.FromResult(action.Execute());
    Task InitAsync(bool isRestart, CancellationToken cancellationToken = default);
}
