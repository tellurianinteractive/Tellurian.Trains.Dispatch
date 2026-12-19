using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;
using DispatchStation = Tellurian.Trains.Dispatch.Trains.Station;
using DispatchStretch = Tellurian.Trains.Dispatch.Layout.DispatchStretch;
using DispatchTrackStretch = Tellurian.Trains.Dispatch.Layout.TrackStretch;
using DispatchTrain = Tellurian.Trains.Dispatch.Trains.Train;
using ModelOperationLocation = Tellurian.Trains.Models.Layouts.OperationLocation;
using ModelStation = Tellurian.Trains.Models.Layouts.Station;
using ModelStationCall = Tellurian.Trains.Models.Timetables.StationCall;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;
using ModelTrain = Tellurian.Trains.Models.Timetables.Train;

namespace Tellurian.Trains.Dispatch.Data.Timetable;

/// <summary>
/// Implementation of <see cref="IBrokerDataProvider"/> that converts a plan of the timetable model
/// (<c>Tellurian.Trains.Models.Timetables</c>) to Dispatch domain types.
/// </summary>
/// <remarks>
/// <para>
/// The rules of the plan are the model's, and only taken from it here: who has a dispatcher, which sessions or days
/// each train runs on (<c>SessionNumbersOf</c>, including the first session's start), and who clears each part of a
/// train's run (<c>DispatchLegs</c>). What is added here is how dispatching works with them: each train is a train of
/// its own on every session or day it runs, with its own state, and a part of a run a dispatcher clears alone through a
/// junction they work from afar is presented together with the part beyond it.
/// </para>
/// <para>
/// Create it from a whole <see cref="Plan"/> so the driver duties are known; created from a timetable only, the first
/// session is decided by each train's own start. The plan is loaded lazily when the first data method is called.
/// </para>
/// </remarks>
public class TimetableBrokerDataProvider : IBrokerDataProvider, ILayoutMapProvider
{
    private readonly Func<Task<Plan>> _planLoader;
    private Plan? _plan;

    private Dictionary<int, OperationPlace>? _placesByModelId;
    private Dictionary<int, DispatchStation>? _desksByControllerId;
    private List<DispatchTrackStretch>? _trackStretches;
    private List<DispatchStretch>? _dispatchStretches;
    private List<DispatchTrain>? _trains;
    private List<TrainStationCall>? _calls;
    private List<TrainSectionDefinition>? _sections;

    /// <summary>
    /// Creates a provider that loads a timetable when first needed.
    /// </summary>
    public TimetableBrokerDataProvider(Func<Task<ModelTimetable>> timetableLoader)
    {
        ArgumentNullException.ThrowIfNull(timetableLoader);
        _planLoader = async () => PlanOf(await timetableLoader().ConfigureAwait(false));
    }

    /// <summary>
    /// Creates a provider from a fully-loaded timetable.
    /// </summary>
    public TimetableBrokerDataProvider(ModelTimetable timetable)
    {
        ArgumentNullException.ThrowIfNull(timetable);
        _plan = PlanOf(timetable);
        _planLoader = () => Task.FromResult(_plan);
    }

    /// <summary>
    /// Creates a provider that loads a whole plan, including its driver duties, when first needed.
    /// </summary>
    public TimetableBrokerDataProvider(Func<Task<Plan>> planLoader)
    {
        _planLoader = planLoader ?? throw new ArgumentNullException(nameof(planLoader));
    }

    /// <summary>
    /// Creates a provider from a fully-loaded plan, including its driver duties.
    /// </summary>
    public TimetableBrokerDataProvider(Plan plan)
    {
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        _planLoader = () => Task.FromResult(_plan);
    }

    /// <summary>
    /// The plan's operation locations, and the desk of every train controller who has one of its own: a dispatcher
    /// that is no place on the layout (<see cref="DispatchStation.IsTrainController"/>).
    /// </summary>
    public async Task<IEnumerable<OperationPlace>> GetOperationPlacesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return [.. _placesByModelId!.Values, .. _desksByControllerId!.Values];
    }

    public async Task<IEnumerable<DispatchTrackStretch>> GetTrackStretchesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _trackStretches!;
    }

    /// <summary>
    /// The plan's dispatch stretches that are between two stations with dispatchers. The train sections are given by
    /// <see cref="GetTrainSectionsAsync"/>, so these are for information only.
    /// </summary>
    public async Task<IEnumerable<DispatchStretch>> GetDispatchStretchesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _dispatchStretches!;
    }

    public async Task<IEnumerable<DispatchTrain>> GetTrainsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _trains!;
    }

    public async Task<IEnumerable<TrainStationCall>> GetTrainStationCallsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _calls!;
    }

    /// <summary>
    /// The fast-clock time a session or day begins (the model's <c>SessionStart</c>).
    /// </summary>
    public async Task<TimeSpan> GetScheduleStartTimeAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _plan!.Timetable.Settings.General.SessionStart;
    }

    /// <summary>
    /// The weekday of the first session or day (the model's <c>StartDay</c>).
    /// </summary>
    public async Task<DayOfWeek> GetFirstSessionWeekdayAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _plan!.Timetable.Settings.General.StartDay;
    }

    public async Task<IEnumerable<TrainSectionDefinition>> GetTrainSectionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _sections!;
    }

    /// <summary>
    /// The track of the layout (the model's <c>LayoutTopology</c>), with the places where the Timetable Planner has them;
    /// null for a layout without track.
    /// </summary>
    public async Task<LayoutMap?> GetLayoutMapAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        return _plan!.Timetable.ToLayoutMap();
    }

    private static Plan PlanOf(ModelTimetable timetable) => new(timetable.Name, timetable);

    /// <summary>
    /// The language of a location's dispatcher: the first language of the country it lies in, as the plan states it,
    /// or the plan's default language when the location has no country.
    /// </summary>
    private static string LanguageOf(ModelOperationLocation location, ModelTimetable timetable) =>
        timetable.Layout.CountryById(location.CountryId)?.PrimaryLanguage is { Length: > 0 } language ? language : timetable.DefaultLanguage;

    private async Task EnsureLoadedAsync()
    {
        _plan ??= await _planLoader().ConfigureAwait(false);
        if (_sections is not null) return;

        var timetable = _plan.Timetable;
        var layout = timetable.Layout;
        _desksByControllerId = DesksOf(timetable);
        _placesByModelId = layout.OperationLocations.ToDictionary(l => l.Id, l => l.ToOperationPlace(LanguageOf(l, timetable), TrainControllerDispatcherIdOf(l)));
        var topology = timetable.ToLayoutTopology();
        _trackStretches = [.. layout.TrackStretches
            .Select(s => s.ToDispatchTrackStretch(_placesByModelId, topology.LineBetween(s.Start.Id, s.End.Id)?.TrafficSide ?? TrafficSide.NotGiven))
            .OfType<DispatchTrackStretch>()];
        var stations = _placesByModelId.Values.OfType<DispatchStation>().ToDictionary(s => s.Id);
        _dispatchStretches = [.. _plan.Timetable.DispatchStretches.Select(s => s.ToDispatchStretch(stations, _trackStretches)).OfType<DispatchStretch>()];
        ConvertTrains();
    }

    /// <summary>
    /// A dispatcher for every train controller with a desk of its own (the model's <c>HasDispatchListOfItsOwn</c>),
    /// by the controller's id. Its id follows the ids of the layout's locations, so that it is the same each time the
    /// plan is loaded; its signature is the initials of its name, made unique among the locations' signatures.
    /// </summary>
    private static Dictionary<int, DispatchStation> DesksOf(ModelTimetable timetable)
    {
        var firstId = timetable.Layout.OperationLocations.Select(l => l.Id).DefaultIfEmpty(0).Max();
        var signatures = timetable.Layout.OperationLocations.Select(l => l.Signature).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var desks = new Dictionary<int, DispatchStation>();
        foreach (var controller in timetable.TrainControllersWithDispatchListOfTheirOwn)
        {
            var signature = UniqueSignature(Initials(controller.Name), signatures);
            signatures.Add(signature);
            desks[controller.Id] = new DispatchStation(controller.Name, signature)
            {
                Id = firstId + controller.Id,
                IsManned = true,
                IsTrainController = true,
                PreferredLanguage = timetable.DefaultLanguage,
            };
        }
        return desks;

        static string Initials(string name) =>
            string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]))) is { Length: > 0 } initials
                ? initials
                : "TC";

        static string UniqueSignature(string signature, HashSet<string> taken)
        {
            if (!taken.Contains(signature)) return signature;
            for (var n = 2; ; n++)
                if (!taken.Contains($"{signature}{n}")) return $"{signature}{n}";
        }
    }

    /// <summary>
    /// The id of the dispatcher of the train controller working a location: the station the controller sits at, or
    /// the controller's desk; null where no train controller works it.
    /// </summary>
    private int? TrainControllerDispatcherIdOf(ModelOperationLocation location) =>
        _plan!.Timetable.TrainControllerOf(location) is { } controller
            ? _plan.Timetable.StationOf(controller)?.Id ?? _desksByControllerId!.GetValueOrDefault(controller.Id)?.Id
            : null;

    /// <summary>
    /// Creates a train of its own for every session or day each train runs on, with its calls and sections.
    /// Session by session, in the timetable's order of trains, so that ids are the same each time the plan is loaded.
    /// </summary>
    private void ConvertTrains()
    {
        _trains = [];
        _calls = [];
        _sections = [];
        var plan = _plan!;
        var settings = plan.Timetable.Settings.General.SessionSettings();
        var sessionsByTrain = plan.Timetable.Trains.ToDictionary(t => t, t => plan.SessionNumbersOf(t));
        var legsByTrain = new Dictionary<ModelTrain, IReadOnlyList<DispatchLeg>>();

        foreach (var session in settings.PeriodNumbers)
        {
            foreach (var modelTrain in plan.Timetable.Trains.Where(t => sessionsByTrain[t].Contains(session)))
            {
                var legs = legsByTrain.TryGetValue(modelTrain, out var cached) ? cached : legsByTrain[modelTrain] = MergedLegs(modelTrain);
                if (legs.Count == 0) continue;
                var run = modelTrain.CallsInRunOrder;
                var offset = TimeSpan.FromDays(session - 1);
                var train = modelTrain.ToDispatchTrain() with
                {
                    OperatingDay = session,
                    DriverDuty = DriverDutyOf(plan, modelTrain, session),
                    Origin = run is [var first, ..] ? _placesByModelId!.GetValueOrDefault(first.OperationLocation.Id) : null,
                    Destination = run is [.., var last] ? _placesByModelId!.GetValueOrDefault(last.OperationLocation.Id) : null,
                    RunBeforeDispatch = UndispatchedRun([.. run.TakeWhile(call => call != legs[0].From), legs[0].From], offset),
                    RunAfterDispatch = UndispatchedRun([.. run.SkipWhile(call => call != legs[^1].To)], offset),
                };
                _trains.Add(train);
                AddCallsAndSections(modelTrain, train, legs, offset);
            }
        }
    }

    /// <summary>
    /// The run between consecutive calls that no one clears, with times <paramref name="offset"/> later for later sessions.
    /// </summary>
    private List<UndispatchedStretch> UndispatchedRun(IReadOnlyList<ModelStationCall> calls, TimeSpan offset) =>
        [.. calls.Zip(calls.Skip(1), (from, to) => new UndispatchedStretch(
            _placesByModelId![from.OperationLocation.Id], from.Track.ToDispatchStationTrack(),
            _placesByModelId[to.OperationLocation.Id], to.Track.ToDispatchStationTrack(),
            from.Departure.Value + offset, to.Arrival.Value + offset))];

    /// <summary>
    /// The identity of the driver duty that works the train from its start on a session: of the plan's duties working
    /// the train in that session, the one whose part begins at the train's first call, or else the first of them.
    /// </summary>
    private static string? DriverDutyOf(Plan plan, ModelTrain train, int session)
    {
        var sessions = Sessions.FromSessionNumbers(session);
        var duties = plan.DriverDutiesWorking(train).Where(d => d.Sessions.Overlaps(sessions)).ToList();
        var start = train.CallsInRunOrder is [var first, ..] ? first : null;
        var fromStart = duties.FirstOrDefault(d => d.Parts.Any(p => p.Train.Equals(train) && p.From.Equals(start)));
        return (fromStart ?? duties.FirstOrDefault())?.Identity;
    }

    /// <summary>
    /// Adds the calls the train is cleared at and a section for each leg. Times are given within the whole period of
    /// operation, <paramref name="offset"/> later for later sessions, so that the trains of all sessions are ordered after each other.
    /// </summary>
    private void AddCallsAndSections(ModelTrain modelTrain, DispatchTrain train, IReadOnlyList<DispatchLeg> legs, TimeSpan offset)
    {
        var points = legs.SelectMany(leg => new[] { leg.From, leg.To }).Distinct().ToList();
        var calls = new Dictionary<ModelStationCall, TrainStationCall>();
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].ToTrainStationCall(train, _placesByModelId!, i) is not { } call) continue;
            calls[points[i]] = call with
            {
                Scheduled = new CallTime { ArrivalTime = call.Scheduled.ArrivalTime + offset, DepartureTime = call.Scheduled.DepartureTime + offset },
                IsArrival = i > 0,
                IsDeparture = i < points.Count - 1
            };
        }
        _calls!.AddRange(calls.Values);

        var run = modelTrain.CallsInRunOrder;
        foreach (var leg in legs)
        {
            if (!calls.TryGetValue(leg.From, out var departure) || !calls.TryGetValue(leg.To, out var arrival)) continue;
            _sections!.Add(new TrainSectionDefinition(departure, arrival, KindOf(_plan!.Timetable, leg))
            {
                FromStation = StationOf(leg.FromDispatcher, leg.FromController),
                ToStation = StationOf(leg.ToDispatcher, leg.ToController),
                TrackStretches = TrackStretchesBetween(run, leg.From, leg.To),
                PassedTracks = run
                    .SkipWhile(call => call != leg.From).Skip(1)
                    .TakeWhile(call => call != leg.To)
                    .DistinctBy(call => call.OperationLocation.Id)
                    .ToDictionary(call => call.OperationLocation.Id, call => call.Track.ToDispatchStationTrack()),
            });
        }
    }

    /// <summary>
    /// How dispatchers act on a leg of the model. The places where someone clears trains include the locations train
    /// controllers work (the timetable's <c>IsDispatchEndpoint</c>).
    /// </summary>
    private static TrainSectionKind KindOf(ModelTimetable timetable, DispatchLeg leg) => leg.Kind switch
    {
        DispatchLegKind.BetweenDispatchers => (timetable.IsDispatchEndpoint(leg.From.OperationLocation), timetable.IsDispatchEndpoint(leg.To.OperationLocation)) switch
        {
            (true, true) => TrainSectionKind.Normal,
            (false, true) => TrainSectionKind.Entering,
            _ => TrainSectionKind.Leaving
        },
        DispatchLegKind.DriverCalls => leg.FromDispatcher is not null || leg.FromController is not null ? TrainSectionKind.OneDispatcherOutbound : TrainSectionKind.OneDispatcherInbound,
        DispatchLegKind.TrainController => TrainSectionKind.TrainController,
        _ => leg.From.OperationLocation.HasDispatcher ? TrainSectionKind.OneDispatcherOutbound : TrainSectionKind.OneDispatcherInbound
    };

    /// <summary>
    /// The model's legs, where a leg a dispatcher clears alone up to a junction they work from afar is presented
    /// together with the leg beyond the junction that they also clear: the dispatcher at Gårdsjö asks Rotebro for a
    /// train Gårdsjö → Tjärby → Rotebro before sending it out, and a driver calling Steinsnes to run Triangeln →
    /// Steinsnes vest → Steinsnes is given the go all the way.
    /// </summary>
    private static List<DispatchLeg> MergedLegs(ModelTrain modelTrain)
    {
        var legs = modelTrain.DispatchLegs.ToList();
        var merged = new List<DispatchLeg>();
        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            if (leg.Kind == DispatchLegKind.OneDispatcher)
            {
                if (!leg.To.OperationLocation.HasDispatcher && i + 1 < legs.Count && legs[i + 1].From == leg.To && Involves(legs[i + 1], leg.FromDispatcher))
                {
                    legs[i + 1] = Merge(leg, legs[i + 1]);
                    continue;
                }
                if (!leg.From.OperationLocation.HasDispatcher && merged.Count > 0 && merged[^1].To == leg.From && Involves(merged[^1], leg.FromDispatcher))
                {
                    merged[^1] = Merge(merged[^1], leg);
                    continue;
                }
            }
            merged.Add(leg);
        }
        return merged;

        static bool Involves(DispatchLeg leg, ModelStation? station) =>
            station is not null && (station.Equals(leg.FromDispatcher) || station.Equals(leg.ToDispatcher));

        static DispatchLeg Merge(DispatchLeg first, DispatchLeg second)
        {
            var other = first.Kind == DispatchLegKind.OneDispatcher ? second : first;
            return new DispatchLeg(first.From, second.To, other.Kind)
            {
                FromDispatcher = other.FromDispatcher,
                ToDispatcher = other.ToDispatcher,
                FromController = other.FromController,
                ToController = other.ToController,
            };
        }
    }

    /// <summary>
    /// The dispatcher clearing an end of a leg: the station whose dispatcher does, or else the desk of the train
    /// controller who does.
    /// </summary>
    private DispatchStation? StationOf(ModelStation? station, TrainController? controller) =>
        station is not null && _placesByModelId!.TryGetValue(station.Id, out var place) ? place as DispatchStation :
        controller is not null ? _desksByControllerId!.GetValueOrDefault(controller.Id) :
        null;

    /// <summary>
    /// The track stretches the train runs on from <paramref name="from"/> to <paramref name="to"/>, in the order of
    /// travel; empty where a stretch between two consecutive places of the run is missing.
    /// </summary>
    private List<DispatchTrackStretch> TrackStretchesBetween(IReadOnlyList<ModelStationCall> run, ModelStationCall from, ModelStationCall to)
    {
        var start = IndexOf(run, from);
        var end = IndexOf(run, to);
        var result = new List<DispatchTrackStretch>();
        for (var i = start; i >= 0 && i < end; i++)
        {
            var a = run[i].OperationLocation.Id;
            var b = run[i + 1].OperationLocation.Id;
            var stretch = _trackStretches!.FirstOrDefault(s =>
                (s.Start.Id == a && s.End.Id == b) || (s.Start.Id == b && s.End.Id == a));
            if (stretch is null) return [];
            result.Add(stretch);
        }
        return result;

        static int IndexOf(IReadOnlyList<ModelStationCall> calls, ModelStationCall call)
        {
            for (var i = 0; i < calls.Count; i++) if (calls[i] == call) return i;
            return -1;
        }
    }
}
