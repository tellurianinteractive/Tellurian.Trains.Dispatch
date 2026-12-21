using Microsoft.Extensions.Logging;
using Tellurian.Trains.Dispatch;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Register;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Brokers;

/// <summary>
/// Central broker for train dispatch operations.
/// </summary>
public partial class Broker : IBroker
{
    private readonly IBrokerDataProvider _configuration;
    private readonly ICompositeStateProvider? _compositeStateProvider;
    private readonly ITrainRegisterProvider? _registerProvider;
    private readonly ILogger<Broker> _logger;
    private readonly TimeProvider _timeProvider = TimeProvider.System;
    private static readonly object NoPane = new(); // The pane of trains when there is only one.

    private ActionStateMachine ActionStateMachine => field ??= new(() => _trainSections.Values, DepartsWithoutRequest);

    private Dictionary<int, DispatchStretch> _dispatchStretches = [];
    private Dictionary<int, TrainSection> _trainSections = [];
    private Dictionary<int, StationDispatcher> _dispatchers = [];
    private readonly LineAgreements _lineAgreements = new();
    private List<TrainRegisterEntry> _register = [];
    private int _lastSequence;

    /// <summary>
    /// Creates a broker that records the state of trains and sections as it changes, and applies it on a restart.
    /// </summary>
    /// <param name="configuration">Data provider for layout and train configuration.</param>
    /// <param name="compositeStateProvider">State provider for event-sourced state persistence.</param>
    /// <param name="logger">Logger instance.</param>
    public Broker(IBrokerDataProvider configuration, ICompositeStateProvider compositeStateProvider, ILogger<Broker> logger)
    {
        _configuration = configuration;
        _compositeStateProvider = compositeStateProvider;
        _logger = logger;
    }

    /// <summary>
    /// Creates a broker that records the train register, every action done, and replays it on a restart to bring back
    /// the state of trains and sections. Each entry is recorded before it is acted on.
    /// </summary>
    /// <param name="configuration">Data provider for layout and train configuration.</param>
    /// <param name="registerProvider">Keeps the train register.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="timeProvider">The real time entries are recorded at; the system's when null.</param>
    public Broker(IBrokerDataProvider configuration, ITrainRegisterProvider registerProvider, ILogger<Broker> logger, TimeProvider? timeProvider = null)
    {
        _configuration = configuration;
        _registerProvider = registerProvider;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public TimeSpan ScheduleStartTime { get; private set; }

    /// <inheritdoc/>
    /// <remarks>False unless set. The agreements are kept over a restart only by the train register.</remarks>
    public bool AllowsDepartureWithoutRequest { get; init; }

    /// <summary>
    /// Gets the composite state provider for recording state changes; null when the broker records the train register.
    /// </summary>
    public ICompositeStateProvider? StateProvider => _compositeStateProvider;

    /// <inheritdoc/>
    public IReadOnlyList<TrainRegisterEntry> Register => _register;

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

    public Task<Option<Station>> SetDispatchedByPhoneAsync(int dispatcherId, bool isDispatchedByPhone, CancellationToken cancellationToken = default) =>
        SetDispatchedByPhoneAsync(dispatcherId, isDispatchedByPhone, at: null, cancellationToken);

    public async Task<Option<Station>> SetDispatchedByPhoneAsync(int dispatcherId, bool isDispatchedByPhone, OperatingTime? at, CancellationToken cancellationToken = default)
    {
        if (!_dispatchers.TryGetValue(dispatcherId, out var dispatcher))
            return Option<Station>.Fail($"Dispatcher with id {dispatcherId} not found");
        var station = dispatcher.Station;
        if (station.IsDispatchedByPhone == isDispatchedByPhone) return Option<Station>.Success(station);
        var entry = new DispatchedByPhoneEntry
        {
            Sequence = _lastSequence + 1,
            RecordedAt = _timeProvider.GetUtcNow(),
            At = at,
            StationId = station.Id,
            IsDispatchedByPhone = isDispatchedByPhone,
        };
        if (_registerProvider is not null) await RecordAsync(entry, cancellationToken).ConfigureAwait(false);
        SetDispatchedByPhone(station, isDispatchedByPhone);
        if (_compositeStateProvider is not null)
            await _compositeStateProvider.DispatchStateProvider.RecordDispatchedByPhoneAsync(station.Id, isDispatchedByPhone, cancellationToken).ConfigureAwait(false);
        Enter(entry);
        return Option<Station>.Success(station);
    }

    // Nothing is requested on a line dispatched by phone, so there is nothing left to agree on.
    private void SetDispatchedByPhone(Station station, bool isDispatchedByPhone)
    {
        station.IsDispatchedByPhone = isDispatchedByPhone;
        if (isDispatchedByPhone) _lineAgreements.EndAllOf(station.Id);
    }

    /// <inheritdoc/>
    public IReadOnlyList<LineAgreement> GetLineAgreementsFor(IDispatcher dispatcher)
    {
        if (!AllowsDepartureWithoutRequest || !_dispatchers.TryGetValue(dispatcher.Id, out var at)) return [];
        return [.. _trainSections.Values
            .Where(section => section.CanBeWithoutRequest)
            .Select(section => section.FromStation!.Id == at.Id ? section.ToStation : section.ToStation!.Id == at.Id ? section.FromStation : null)
            .OfType<Station>()
            .DistinctBy(neighbour => neighbour.Id)
            .OrderBy(neighbour => neighbour.Name, StringComparer.CurrentCulture)
            .Select(neighbour => new LineAgreement(at.Station, neighbour, _lineAgreements.StateFor(at.Id, neighbour.Id)))];
    }

    /// <inheritdoc/>
    public bool DepartsWithoutRequest(TrainSection section) =>
        AllowsDepartureWithoutRequest &&
        section.CanBeWithoutRequest &&
        _lineAgreements.StateFor(section.FromStation!.Id, section.ToStation!.Id) == LineAgreementState.Agreed;

    /// <inheritdoc/>
    public async Task<Option<LineAgreement>> ExecuteAsync(LineAgreementAction action, IDispatcher dispatcher, int neighbourId, OperatingTime? at, CancellationToken cancellationToken = default)
    {
        if (GetLineAgreementsFor(dispatcher).FirstOrDefault(line => line.Neighbour.Id == neighbourId) is not { } agreement)
            return Option<LineAgreement>.Fail($"{dispatcher.Name} has no line to {neighbourId} where trains can depart without a request.");
        if (!agreement.Actions.Contains(action))
            return Option<LineAgreement>.Fail($"{action} is not possible now for the line between {dispatcher.Name} and {agreement.Neighbour.Name}.");
        var entry = new LineAgreementEntry
        {
            Sequence = _lastSequence + 1,
            RecordedAt = _timeProvider.GetUtcNow(),
            At = at,
            DispatcherId = dispatcher.Id,
            NeighbourId = neighbourId,
            Action = action,
        };
        if (_registerProvider is not null) await RecordAsync(entry, cancellationToken).ConfigureAwait(false);
        _lineAgreements.Do(action, dispatcher.Id, neighbourId);
        Enter(entry);
        return Option<LineAgreement>.Success(agreement with { State = _lineAgreements.StateFor(dispatcher.Id, neighbourId) });
    }

    public async Task<Option<ActionContext>> ExecuteAsync(ActionContext action, OperatingTime? at, CancellationToken cancellationToken = default)
    {
        var entry = new TrainActionEntry
        {
            Sequence = _lastSequence + 1,
            RecordedAt = _timeProvider.GetUtcNow(),
            At = at,
            SectionId = action.Section.Id,
            Action = action.Action,
            DispatcherId = action.Dispatcher.Id,
            PassedPlaceId = action.PassTarget?.Id,
        };
        var arrivesAlso = action.ArrivesAlso;
        Option<ActionContext> result;
        if (_registerProvider is not null)
        {
            // Recorded before it is done: what dispatchers are shown is never more than a restart can replay.
            await RecordAsync(entry, cancellationToken).ConfigureAwait(false);
            result = action.Execute();
        }
        else
        {
            result = await action.ExecuteAndRecordAsync(_compositeStateProvider, cancellationToken).ConfigureAwait(false);
        }
        if (!result.HasValue) return result;
        SetObservedTimes(action, at, arrivesAlso);
        Enter(entry);
        return result;
    }

    /// <inheritdoc />
    public async Task<Option<TrainStationCall>> ChangeTrackAsync(
        TrainSection section, bool isAtDeparture, StationTrack track, IDispatcher dispatcher, OperatingTime? at, CancellationToken cancellationToken = default)
    {
        var call = isAtDeparture ? section.Departure : section.Arrival;
        if ((isAtDeparture ? section.DepartureTrackDispatcher : section.ArrivalTrackDispatcher)?.Id != dispatcher.Id)
            return Option<TrainStationCall>.Fail($"{dispatcher.Name} cannot change the track of {section.Train.Identity} at {call.At.Name} now.");
        if (!call.At.Tracks.Contains(track))
            return Option<TrainStationCall>.Fail($"{call.At.Name} has no track {track}.");
        if ((isAtDeparture ? call.DepartureTrack : call.Track) == track) return Option<TrainStationCall>.Success(call);
        var entry = new TrackChangedEntry
        {
            Sequence = _lastSequence + 1,
            RecordedAt = _timeProvider.GetUtcNow(),
            At = at,
            SectionId = section.Id,
            IsAtDeparture = isAtDeparture,
            Track = track.Number,
            DispatcherId = dispatcher.Id,
        };
        if (_registerProvider is not null) await RecordAsync(entry, cancellationToken).ConfigureAwait(false);
        call.ChangeTrack(track, isAtDeparture);
        Enter(entry);
        return Option<TrainStationCall>.Success(call);
    }

    private async Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken)
    {
        await _registerProvider!.RecordAsync(entry, cancellationToken).ConfigureAwait(false);
        _lastSequence = entry.Sequence;
    }

    private void Enter(TrainRegisterEntry entry)
    {
        _register.Add(entry);
        _lastSequence = Math.Max(_lastSequence, entry.Sequence);
    }

    // A departure and an arrival get the time they were marked at, which tells how late the train is; so does the
    // arrival the action also marks (ArrivesAlso).
    private void SetObservedTimes(ActionContext action, OperatingTime? at, TrainSection? arrivesAlso)
    {
        if (at is null) return;
        var section = action.Section;
        var moment = at.InPeriod(ScheduleStartTime);
        if (arrivesAlso is not null) arrivesAlso.Arrival.ArrivedAt = moment;
        // Accepting is the go where the driver calls or the other station is dispatched by phone: the train has departed.
        if (action.Action == DispatchAction.Depart || action.Action == DispatchAction.Accept && section.State == DispatchState.Departed)
            section.Departure.DepartedAt = moment;
        else if (action.Action == DispatchAction.Arrive)
            section.Arrival.ArrivedAt = moment;
    }

    // Does again what the entries of the register tell, in order, as it was done before a restart. An entry that cannot be
    // done, which also failed when it was recorded, is left out.
    private async Task ReplayRegisterAsync(CancellationToken cancellationToken)
    {
        var entries = await _registerProvider!.ReadAsync(cancellationToken).ConfigureAwait(false);
        var skipped = 0;
        foreach (var entry in entries)
        {
            _lastSequence = Math.Max(_lastSequence, entry.Sequence);
            if (Replay(entry)) Enter(entry);
            else skipped++;
        }
        LogRegisterReplayed(entries.Count - skipped, skipped);
    }

    private bool Replay(TrainRegisterEntry entry) => entry switch
    {
        TrainActionEntry done => Replay(done),
        DispatchedByPhoneEntry byPhone => Replay(byPhone),
        TrackChangedEntry changed => Replay(changed),
        LineAgreementEntry agreement => Replay(agreement),
    };

    private bool Replay(TrainActionEntry done)
    {
        if (!_trainSections.TryGetValue(done.SectionId, out var section) || !_dispatchers.TryGetValue(done.DispatcherId, out var dispatcher))
            return false;
        var passTarget = done.PassedPlaceId is { } placeId ? section.IntermediateControlPoints.FirstOrDefault(p => p.Id == placeId) : null;
        var action = new ActionContext(section, done.Action, dispatcher, passTarget);
        var arrivesAlso = action.ArrivesAlso;
        if (!action.Execute().HasValue) return false;
        SetObservedTimes(action, done.At, arrivesAlso);
        return true;
    }

    private bool Replay(TrackChangedEntry changed)
    {
        if (!_trainSections.TryGetValue(changed.SectionId, out var section)) return false;
        var call = changed.IsAtDeparture ? section.Departure : section.Arrival;
        if (call.At.Tracks.FirstOrDefault(track => track.Number == changed.Track) is not { } track) return false;
        call.ChangeTrack(track, changed.IsAtDeparture);
        return true;
    }

    private bool Replay(DispatchedByPhoneEntry byPhone)
    {
        if (!_dispatchers.TryGetValue(byPhone.StationId, out var dispatcher)) return false;
        SetDispatchedByPhone(dispatcher.Station, byPhone.IsDispatchedByPhone);
        return true;
    }

    private bool Replay(LineAgreementEntry agreement)
    {
        if (!_dispatchers.ContainsKey(agreement.DispatcherId) || !_dispatchers.ContainsKey(agreement.NeighbourId)) return false;
        _lineAgreements.Do(agreement.Action, agreement.DispatcherId, agreement.NeighbourId);
        return true;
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

        _register = [];
        _lastSequence = 0;
        _lineAgreements.Clear();

        // On restart, replay the train register, or apply saved state from the composite state provider.
        if (isRestart && _registerProvider is { HasEntries: true })
        {
            await ReplayRegisterAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (isRestart && _compositeStateProvider is { HasAnySavedState: true })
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
            LogStateRestored(_compositeStateProvider.GetType().Name);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Replayed {EntryCount} entries of the train register; {SkippedCount} could not be done and were left out.")]
    private partial void LogRegisterReplayed(int entryCount, int skippedCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Restored the dispatch state from {StateProvider}.")]
    private partial void LogStateRestored(string stateProvider);
}
