using Microsoft.Extensions.Logging;
using Tellurian.Trains.Dispatch;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Brokers;

/// <summary>
/// Central broker for train dispatch operations.
/// </summary>
/// <param name="configuration">Data provider for layout and train configuration.</param>
/// <param name="compositeStateProvider">State provider for event-sourced state persistence.</param>
/// <param name="logger">Logger instance.</param>
public class Broker(
    IBrokerDataProvider configuration,
    ICompositeStateProvider compositeStateProvider,
    ILogger<Broker> logger) : IBroker
{
    private readonly IBrokerDataProvider _configuration = configuration;
    private readonly ICompositeStateProvider _compositeStateProvider = compositeStateProvider;
    private readonly ILogger<Broker> _logger = logger;
    private static readonly object NoPane = new(); // The pane of trains when there is only one.

    private ActionStateMachine ActionStateMachine => field ??= new(() => _trainSections.Values);

    private Dictionary<int, DispatchStretch> _dispatchStretches = [];
    private Dictionary<int, TrainSection> _trainSections = [];
    private Dictionary<int, StationDispatcher> _dispatchers = [];

    /// <inheritdoc/>
    public TimeSpan ScheduleStartTime { get; private set; }

    /// <summary>
    /// Gets the composite state provider for recording state changes.
    /// </summary>
    public ICompositeStateProvider StateProvider => _compositeStateProvider;

    public IEnumerable<TrainSection> TrainSections => _trainSections.Values;

    public bool DependsOnOperatingDay { get; private set; }

    /// <inheritdoc/>
    public DayOfWeek FirstSessionWeekday { get; private set; } = DayOfWeek.Monday;

    public Option<OperatingTime> OperatingTimeFrom(ClockTime? clockTime)
    {
        if (clockTime is not { } clock) return Option<OperatingTime>.Fail(OperatingTimeErrors.ClockTimeUnknown);
        var time = clock.TimeOfDay;
        var day = clock.Day.Kind switch
        {
            ClockDayKind.Session => clock.Day.Number,
            ClockDayKind.Weekday => ((clock.Day.Number - (int)FirstSessionWeekday + 7) % 7) + 1,
            _ => 0,
        };
        if (day > 0) return Option<OperatingTime>.Success(OperatingTime.FromClock(day, time, ScheduleStartTime));
        if (DependsOnOperatingDay) return Option<OperatingTime>.Fail(OperatingTimeErrors.OperatingDayUnknown);
        var dayBeingWorked = _trainSections.Values
            .Where(ts => ts.IsAwaitingDispatch)
            .Select(ts => ts.Train.OperatingDay)
            .DefaultIfEmpty(1)
            .Min();
        return Option<OperatingTime>.Success(new OperatingTime(dayBeingWorked, time));
    }

    public IEnumerable<TrainSection> GetArrivalsFor(IDispatcher dispatcher, int maxItems) =>
        ArrivalsOf(dispatcher).Take(maxItems);

    public IEnumerable<TrainSection> GetDeparturesFor(IDispatcher dispatcher, int maxItems) =>
        DeparturesOf(dispatcher).Take(maxItems);

    public StationTrains GetCurrentTrainsFor(IDispatcher dispatcher, OperatingTime? now, int maxAhead, Func<TrainSection, object?>? paneOf = null)
    {
        var dayStart = ScheduleStartTime;
        var nowInPeriod = now?.InPeriod(dayStart);
        var trains = ArrivalsOf(dispatcher)
            .Select(ts => (Section: ts, IsArrival: true, Time: ts.ScheduledArrivalInPeriod(dayStart), IsDelayed: now is { } a && ts.IsDelayedArrivalAt(a, dayStart)))
            .Concat(DeparturesOf(dispatcher)
                .Select(ts => (Section: ts, IsArrival: false, Time: ts.ScheduledDepartureInPeriod(dayStart), IsDelayed: now is { } d && ts.IsDelayedDepartureAt(d, dayStart))))
            .OrderBy(t => t.Time)
            .ThenBy(t => t.IsArrival ? 0 : 1)
            .ThenBy(t => t.Section.Id)
            .ToList();
        var shown = trains.Where(t => t.IsDelayed)
            .Concat(trains
                .Where(t => nowInPeriod is not { } time || t.Time >= time)
                .GroupBy(t => paneOf?.Invoke(t.Section) ?? NoPane)
                .SelectMany(pane => pane.Take(maxAhead)))
            .ToHashSet();
        return new StationTrains(
            [.. trains.Where(t => t.IsArrival && shown.Contains(t)).Select(t => t.Section)],
            [.. trains.Where(t => !t.IsArrival && shown.Contains(t)).Select(t => t.Section)]);
    }

    private IEnumerable<TrainSection> ArrivalsOf(IDispatcher dispatcher) =>
        _trainSections.Values
        .Where(ts => ts.IsVisibleForDispatcher && ts.ArrivalDispatcher?.Id == dispatcher.Id)
        .OrderBy(ts => ts.ScheduledArrivalInPeriod(ScheduleStartTime))
        .ThenBy(ts => ts.Id);

    private IEnumerable<TrainSection> DeparturesOf(IDispatcher dispatcher) =>
        _trainSections.Values
        .Where(ts => ts.IsVisibleForDispatcher && ts.DepartureDispatcher?.Id == dispatcher.Id)
        .OrderBy(ts => ts.ScheduledDepartureInPeriod(ScheduleStartTime))
        .ThenBy(ts => ts.Id);


    public IEnumerable<ActionContext> GetActionsFor(TrainSection section, IDispatcher dispatcher) =>
        ActionStateMachine.GetAvailableActions(section, dispatcher);

    public IEnumerable<ActionContext> GetArrivalActionsFor(IDispatcher dispatcher, int maxItems) =>
        GetArrivalsFor(dispatcher, maxItems).SelectMany(ts => GetActionsFor(ts, dispatcher));

    public IEnumerable<ActionContext> GetDepartureActionsFor(IDispatcher dispatcher, int maxItems) =>
        GetDeparturesFor(dispatcher, maxItems).SelectMany(ts => GetActionsFor(ts, dispatcher));

    public IEnumerable<IDispatcher> GetDispatchers() => _dispatchers.Values;

    public async Task<Option<Station>> SetDispatchedByPhoneAsync(int dispatcherId, bool isDispatchedByPhone, CancellationToken cancellationToken = default)
    {
        if (!_dispatchers.TryGetValue(dispatcherId, out var dispatcher))
            return Option<Station>.Fail($"Dispatcher with id {dispatcherId} not found");
        var station = dispatcher.Station;
        if (station.IsDispatchedByPhone == isDispatchedByPhone) return Option<Station>.Success(station);
        station.IsDispatchedByPhone = isDispatchedByPhone;
        await _compositeStateProvider.DispatchStateProvider.RecordDispatchedByPhoneAsync(station.Id, isDispatchedByPhone, cancellationToken).ConfigureAwait(false);
        return Option<Station>.Success(station);
    }

    public async Task InitAsync(bool isRestart, CancellationToken cancellationToken = default)
    {
        var op = await _configuration.GetOperationPlacesAsync(cancellationToken).ConfigureAwait(false);
        var operationPlaces = op.ToDictionary(p => p.Id);
        _dispatchers = operationPlaces.Values.OfType<Station>().Select(s => new StationDispatcher(s, this)).ToDictionary(d => d.Id);
        foreach (var dispatcher in _dispatchers.Values)
        {
            dispatcher.Station.Dispatcher = dispatcher;
        }
        ResolveSignalControlledPlaceControlledBy(_dispatchers, operationPlaces);
        var ts = await _configuration.GetTrackStretchesAsync(cancellationToken).ConfigureAwait(false);
        var trackStretches = ts.ToDictionary(ts => ts.Id);
        var ds = await _configuration.GetDispatchStretchesAsync(cancellationToken).ConfigureAwait(false);
        _dispatchStretches = ds.ToDictionary(ds => ds.Id);

        // Always load initial configuration from data provider
        var trains = await _configuration.GetTrainsAsync(cancellationToken).ConfigureAwait(false);
        var calls = await _configuration.GetTrainStationCallsAsync(cancellationToken).ConfigureAwait(false);
        ScheduleStartTime = await _configuration.GetScheduleStartTimeAsync(cancellationToken).ConfigureAwait(false);
        FirstSessionWeekday = await _configuration.GetFirstSessionWeekdayAsync(cancellationToken).ConfigureAwait(false);
        var definitions = (await _configuration.GetTrainSectionsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        var trainSections = definitions.Count > 0
            ? definitions.ToTrainSections(_logger)
            : calls.ToTrainSections(_dispatchStretches.Values, _logger);
        _trainSections = WithUpdatedPrevious(trainSections).ToDictionary(d => d.Id);
        DependsOnOperatingDay = HasDifferentTrainsOnDifferentDays(_trainSections.Values);
        LinkTrainsInDuties(_trainSections.Values);

        // On restart, apply saved state from composite state provider
        if (isRestart && _compositeStateProvider.HasAnySavedState)
        {
            // Build dictionaries for trains and calls once
            var trainsById = _trainSections.Values
                .Select(s => s.Departure.Train)
                .DistinctBy(t => t.Id)
                .ToDictionary(t => t.Id);
            var callsById = _trainSections.Values
                .SelectMany(s => new[] { s.Departure, s.Arrival })
                .DistinctBy(c => c.Id)
                .ToDictionary(c => c.Id);

            await _compositeStateProvider.ApplyAllStateAsync(
                _trainSections,
                trainsById,
                callsById,
                operationPlaces,
                trackStretches,
                cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Restored state from composite state provider");
        }

        static void ResolveSignalControlledPlaceControlledBy(Dictionary<int, StationDispatcher> _dispatchers, Dictionary<int, OperationPlace> operationPlaces)
        {
            foreach (var scp in operationPlaces.Values.OfType<SignalControlledPlace>())
            {
                if (_dispatchers.TryGetValue(scp.ControlledByDispatcherId, out var controller))
                {
                    scp.ControlledBy = controller;
                }
            }
        }

        static bool HasDifferentTrainsOnDifferentDays(IEnumerable<TrainSection> sections)
        {
            var trainsByDay = sections
                .Select(ts => ts.Train)
                .DistinctBy(t => t.Id)
                .GroupBy(t => t.OperatingDay)
                .Select(day => day.Select(t => (t.Company.Signature, t.Identity.Prefix, t.Identity.Number)).ToHashSet())
                .ToList();
            return trainsByDay.Count > 1 && trainsByDay.Skip(1).Any(day => !day.SetEquals(trainsByDay[0]));
        }

        // A train starting where no dispatcher checks its manning is manned with the earlier trains of its duty that day,
        // and is the return train of the duty's train before it, when that one ends there.
        static void LinkTrainsInDuties(IEnumerable<TrainSection> sections)
        {
            var ends = sections
                .GroupBy(s => s.Train.Id)
                .ToDictionary(train => train.Key, train => train.MaxBy(s => s.Departure.SequenceNumber)!.Arrival.At);
            var starts = sections
                .Where(s => s.Previous is null)
                .DistinctBy(s => s.Train.Id)
                .Where(s => s.Train.DriverDuty is not null)
                .GroupBy(s => (s.Train.DriverDuty, s.Train.OperatingDay));
            foreach (var duty in starts)
            {
                var inOrder = duty.OrderBy(s => s.Departure.Scheduled.DepartureTime).ToList();
                for (var i = 1; i < inOrder.Count; i++)
                {
                    var train = inOrder[i].Train;
                    var start = train.Origin ?? inOrder[i].Departure.At;
                    if (start is Station { IsManned: true }) continue;
                    train.EarlierInDuty = [.. inOrder.Take(i).Select(s => s.Train)];
                    var before = inOrder[i - 1].Train;
                    if ((before.Destination ?? ends[before.Id]).Equals(start)) before.ReturnTrain = train;
                }
            }
        }

        // This function eliminates the need to serialize the Previous propery and cause deep dependency graphs.
        static IEnumerable<TrainSection> WithUpdatedPrevious(IEnumerable<TrainSection> trainSections)
        {
            var sections = trainSections.ToList();
            foreach (var train in sections.GroupBy(ts => ts.Train.Id))
            {
                TrainSection? previous = null;
                foreach (var trainSection in train.OrderBy(ts => ts.Departure.SequenceNumber))
                {
                    if (previous is null) trainSection.Train.StartStation = trainSection.Departure.At as Station;
                    trainSection.Previous = previous;
                    previous = trainSection;
                }
            }
            return sections;
        }
    }
}

