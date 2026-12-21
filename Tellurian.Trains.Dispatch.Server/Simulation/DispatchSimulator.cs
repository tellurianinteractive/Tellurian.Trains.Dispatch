using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Simulation;

// Dispatchers played by the server, at every station not left to people: at each moment they do what a dispatcher
// following the timetable would do by then. They man trains, request, accept, depart, pass signals and mark arrivals,
// through the broker like any dispatcher, so it is all in the train register. What a person must decide (rejecting,
// revoking, canceling, aborting, undoing) they never do, and they wait for the stations people work.
// The broker lets only one train have each track of the line; when it is taken they wait, and never ask for the other track.
// At a station they keep trains apart themselves: the first train has its track, and another changes to a free one or waits.
// Two share a track only when it is long enough.
// Some trains start late and some lose time on the line, and some freight trains run early, at random as the settings say.
// Not thread-safe: called under the broker's lock.
public sealed class DispatchSimulator(IBroker broker, SimulatorSettings settings)
{
    private const int MostRounds = 20;

    // How long a train that has ended its run stands on its track.
    private static readonly TimeSpan StandingAfterEnd = TimeSpan.FromMinutes(10);

    // Who is on each station track, or has it cleared; worked out anew when something has been done.
    private ILookup<(int PlaceId, string Track), Train>? _holders;
    private HashSet<int> _endedTrains = [];

    // Arrivals and passages first, since they free the line for the trains waiting to depart.
    private static readonly DispatchAction[] ActionsInOrder =
        [DispatchAction.Arrive, DispatchAction.Pass, DispatchAction.Depart, DispatchAction.Accept, DispatchAction.Request, DispatchAction.AssignDriver];

    private readonly Random _random = settings.Seed is { } seed ? new Random(seed) : new Random();
    private readonly Dictionary<int, TimeSpan> _startDelays = [];
    private readonly Dictionary<int, TimeSpan> _lineDelays = [];
    private OperatingTime? _now;

    private TimeSpan DayStart => broker.ScheduleStartTime;

    // Does what is due at the moment, and what that in turn makes due, such as accepting what was just requested.
    // Returns the actions done, in order.
    public async Task<IReadOnlyList<ActionContext>> DispatchAsync(OperatingTime now, CancellationToken cancellationToken = default)
    {
        _now = now;
        _holders = null;
        var moment = now.InPeriod(DayStart);
        var dispatchers = broker.GetDispatchers().Where(IsSimulated).ToList();
        var done = new List<ActionContext>();
        for (var round = 0; round < MostRounds; round++)
        {
            var due = broker.TrainSections
                .Where(section => IsWithinReach(section, moment))
                .SelectMany(section => dispatchers.SelectMany(dispatcher => broker.GetActionsFor(section, dispatcher)))
                .Where(action => ActionsInOrder.Contains(action.Action))
                .DistinctBy(action => (action.Section.Id, action.Action, action.PassTarget?.Id))
                .Where(action => IsDue(action, moment))
                .OrderBy(action => Array.IndexOf(ActionsInOrder, action.Action))
                .ThenBy(action => action.Section.ScheduledDepartureInPeriod(DayStart))
                .ToList();
            var doneBefore = done.Count;
            foreach (var action in due)
            {
                // An action done before in the round may have changed whether this one may be done.
                if (!IsStillAvailable(action) || !IsDue(action, moment)) continue;
                await ChangeTrackWhenTakenAsync(action, now, cancellationToken);
                var result = await broker.ExecuteAsync(action, now, cancellationToken);
                _holders = null;
                if (result.HasValue) done.Add(action);
            }
            if (done.Count == doneBefore) break;
        }
        return done;
    }

    // Accepts that trains depart without a request where a person at the other end has proposed it; never proposes or
    // revokes it. Returns the agreements made.
    public async Task<IReadOnlyList<LineAgreement>> AcceptProposalsAsync(OperatingTime now, CancellationToken cancellationToken = default)
    {
        var accepted = new List<LineAgreement>();
        foreach (var dispatcher in broker.GetDispatchers().Where(IsSimulated).ToList())
        {
            foreach (var proposed in broker.GetLineAgreementsFor(dispatcher).Where(line => line.State == LineAgreementState.ProposedByNeighbour))
            {
                var result = await broker.ExecuteAsync(LineAgreementAction.Accept, dispatcher, proposed.Neighbour.Id, now, cancellationToken);
                if (result.Value is { } agreement) accepted.Add(agreement);
            }
        }
        return accepted;
    }

    private bool IsSimulated(IDispatcher dispatcher) =>
        !settings.StationsLeftToPeople.Any(station =>
            string.Equals(station, dispatcher.Signature, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(station, dispatcher.Name, StringComparison.OrdinalIgnoreCase));

    private bool IsWithinReach(TrainSection section, TimeSpan moment) =>
        section.IsAwaitingDispatch &&
        section.ScheduledDepartureInPeriod(DayStart) - Minutes(settings.MinutesManningBeforeDeparture + settings.MinutesRequestingBeforeDeparture) <= moment;

    private bool IsStillAvailable(ActionContext action) =>
        broker.GetActionsFor(action.Section, action.Dispatcher)
            .Any(available => available.Action == action.Action && available.PassTarget?.Id == action.PassTarget?.Id);

    private bool IsDue(ActionContext action, TimeSpan moment)
    {
        var section = action.Section;
        return action.Action switch
        {
            DispatchAction.AssignDriver => moment >= ReadyAt(section) - Minutes(settings.MinutesManningBeforeDeparture) && TrackFor(section.Departure, isAtDeparture: true) is not null,
            DispatchAction.Request => moment >= ReadyAt(section) - Minutes(settings.MinutesRequestingBeforeDeparture) && TrackFor(section.Arrival) is not null,
            // The driver or the phone station asks, and accepting is the go: as departing.
            DispatchAction.Accept when section.IsAcceptTheGo => IsReadyToDepart(section, moment) && TrackFor(section.Arrival) is not null,
            DispatchAction.Accept when section.State == DispatchState.Requested => TrackFor(section.Arrival) is not null,
            // Sending to a station dispatched by phone: accepting on its behalf, as when requesting.
            DispatchAction.Accept => moment >= ReadyAt(section) - Minutes(settings.MinutesRequestingBeforeDeparture) && TrackFor(section.Arrival) is not null,
            // Not accepted before, so there must be a track for it here.
            DispatchAction.Depart when broker.DepartsWithoutRequest(section) && section.State != DispatchState.Accepted =>
                IsReadyToDepart(section, moment) && TrackFor(section.Arrival) is not null,
            DispatchAction.Depart => IsReadyToDepart(section, moment),
            DispatchAction.Pass => moment >= PassingAt(section) && CanEnterBlockAt(section, section.CurrentTrackStretchIndex + 1),
            DispatchAction.Arrive => moment >= ExpectedArrival(section),
            _ => false,
        };
    }

    private bool IsReadyToDepart(TrainSection section, TimeSpan moment) =>
        moment >= ReadyAt(section) && IsAtStation(section, moment) && CanDepart(section);

    // When the train can leave in the section: as scheduled, late or early as it started, or the least time at the
    // station after arriving late. A freight train that arrives early stands as long as scheduled and leaves as early as it came, but
    // never more than the most it may start early; a passenger train never leaves before its time.
    private TimeSpan ReadyAt(TrainSection section)
    {
        var scheduled = section.ScheduledDepartureInPeriod(DayStart);
        if (section.Previous is not { } previous) return scheduled + StartDelayOf(section.Departure.Train);
        var arrival = ArrivalOf(previous);
        var scheduledArrival = previous.ScheduledArrivalInPeriod(DayStart);
        if (section.Departure.Train.IsFreight && arrival < scheduledArrival)
            return Max(arrival + Max(scheduled - scheduledArrival, LeastStandAt(section.Departure)), scheduled - Minutes(settings.FreightMaxEarlyMinutes));
        return Max(scheduled, arrival + LeastStandAt(section.Departure));
    }

    private TimeSpan LeastStandAt(TrainStationCall call) =>
        Minutes(call.IsPassengerStop ? settings.MinimumMinutesForPassengers : settings.MinimumMinutesAtStation);

    private TimeSpan ArrivalOf(TrainSection section) => section.Arrival.ArrivedAt ?? ExpectedArrival(section);

    private TimeSpan ExpectedArrival(TrainSection section) =>
        (section.Departure.DepartedAt ?? ReadyAt(section)) + TimeOnTheLine(section);

    private TimeSpan TimeOnTheLine(TrainSection section) =>
        Max(Minutes(1), section.ScheduledArrivalInPeriod(DayStart) - section.ScheduledDepartureInPeriod(DayStart)) + LineDelayOf(section);

    // The signal ending the current block is passed after the part of the time on the line the train has run by then.
    private TimeSpan PassingAt(TrainSection section)
    {
        var departed = section.Departure.DepartedAt ?? ReadyAt(section);
        var part = (section.CurrentTrackStretchIndex + 1) / (double)Math.Max(1, section.TotalTrackStretches);
        return departed + TimeOnTheLine(section) * part;
    }

    // The train is at the station it departs from: it has arrived there, or, starting, its duty's earlier trains have ended.
    private bool IsAtStation(TrainSection section, TimeSpan moment)
    {
        if (section.Previous is not { } previous)
            return section.Departure.Train.EarlierInDuty.All(HasEnded);
        if (previous.Arrival.ArrivedAt is not null) return true;
        // Where no one marks the arrival, the train is there when it is expected to be.
        return (previous.ArrivingDispatcher is null || previous.State == DispatchState.Arrived) && moment >= ExpectedArrival(previous);
    }

    // The driver's earlier train has ended: it is canceled or aborted, or every section of it is marked as arrived.
    private bool HasEnded(Train train) =>
        train.IsCanceledOrAborted ||
        broker.TrainSections.Where(s => s.Departure.Train.Id == train.Id).All(s => s.State == DispatchState.Arrived || s.IsOnlyByPhone);

    // The track for a train at a station: its own when there is room, or else the nearest free one; null when none is.
    private StationTrack? TrackFor(TrainStationCall call, bool isAtDeparture = false)
    {
        var current = isAtDeparture ? call.DepartureTrack : call.Track;
        return call.At is not Station || call.At.Tracks.Count == 0 || HasRoom(call, current) ? current
            : call.At.Tracks
                .Where(track => !HoldersOf(call, track).Any())
                .OrderBy(track => Math.Abs(track.DisplayOrder - current.DisplayOrder))
                .FirstOrDefault();
    }

    private bool HasRoom(TrainStationCall call, StationTrack track) =>
        HoldersOf(call, track).Count() < (track.MaxLength >= settings.MetresForTwoTrains ? 2 : 1);

    // The other trains on the track, or with it cleared. A train that has ended counts as the same as one of its duty that
    // leaves from there.
    private IEnumerable<Train> HoldersOf(TrainStationCall call, StationTrack track)
    {
        var holders = (_holders ??= FindHolders())[(call.At.Id, track.Number)].Where(train => train.Id != call.Train.Id).ToList();
        return holders.Where(holder =>
            !_endedTrains.Contains(holder.Id) ||
            !holders.Append(call.Train).Any(next => next.EarlierInDuty.Any(earlier => earlier.Id == holder.Id)));
    }

    private ILookup<(int PlaceId, string Track), Train> FindHolders()
    {
        _endedTrains = [.. broker.TrainPositionsAt(_now, StandingAfterEnd).OfType<TrainAtPlace>().Where(at => at.Next is null).Select(at => at.Train.Id)];
        return broker.TrackUsesAt(_now, StandingAfterEnd).OfType<StationTrackUse>()
            .DistinctBy(use => (use.Place.Id, use.Track.Number, use.Train.Id))
            .ToLookup(use => (use.Place.Id, use.Track.Number), use => use.Train);
    }

    // When a train is manned or accepted and its track is taken, it gets the free one found for it; so too when it departs
    // without being accepted, unless a person dispatches the station it goes to.
    private async Task ChangeTrackWhenTakenAsync(ActionContext action, OperatingTime now, CancellationToken cancellationToken)
    {
        var isWithoutRequest = action.Action == DispatchAction.Depart && action.Section.State != DispatchState.Accepted && broker.DepartsWithoutRequest(action.Section);
        if (action.Action is not (DispatchAction.AssignDriver or DispatchAction.Accept) && !isWithoutRequest) return;
        var dispatcher = isWithoutRequest ? action.Section.ArrivalTrackDispatcher : action.Dispatcher;
        if (dispatcher is null || !IsSimulated(dispatcher)) return;
        var isAtDeparture = action.Action == DispatchAction.AssignDriver;
        var call = isAtDeparture ? action.Section.Departure : action.Section.Arrival;
        if (TrackFor(call, isAtDeparture) is not { } track || track == (isAtDeparture ? call.DepartureTrack : call.Track)) return;
        await broker.ChangeTrackAsync(action.Section, isAtDeparture, track, dispatcher, now, cancellationToken);
    }

    // Departing: no train on its way against it on a single track, and the first block is free.
    private bool CanDepart(TrainSection section) =>
        !OthersOnTheLine(section, DispatchState.Departed).Any(other => MeetsOnSingleTrack(section, other)) &&
        CanEnterBlockAt(section, 0);

    // The block starting at the track stretch is free: no other train is in it, unless it meets it on a double track.
    private bool CanEnterBlockAt(TrainSection section, int index)
    {
        var block = BlockFrom(section, index);
        return !OthersOnTheLine(section, DispatchState.Departed).Any(other =>
            Occupied(other).Any(stretch => block.Contains(stretch) && (!IsOpposite(section, other, stretch) || IsSingleTrack(stretch))));
    }

    private IEnumerable<TrainSection> OthersOnTheLine(TrainSection section, params DispatchState[] states) =>
        section.TrackStretches.Count == 0 ? [] :
        broker.TrainSections.Where(other =>
            other.Id != section.Id && states.Contains(other.State) && other.TrackStretches.Any(section.TrackStretches.Contains));

    private static bool MeetsOnSingleTrack(TrainSection section, TrainSection other) =>
        Remaining(other).Any(stretch => section.TrackStretches.Contains(stretch) && IsSingleTrack(stretch) && IsOpposite(section, other, stretch));

    // The track stretches of the block a train on its way is in.
    private static IEnumerable<TrackStretch> Occupied(TrainSection section) =>
        section.TrackStretches.Take(section.CurrentTrackStretchIndex + 1).Skip(BlockStart(section));

    // The track stretches the train still has ahead, the block it is in included; all of them before it departs.
    private static IEnumerable<TrackStretch> Remaining(TrainSection section) =>
        section.State == DispatchState.Departed ? section.TrackStretches.Skip(BlockStart(section)) : section.TrackStretches;

    private static int BlockStart(TrainSection section)
    {
        var index = Math.Min(section.CurrentTrackStretchIndex, section.TrackStretches.Count - 1);
        while (index > 0 && !IsBlockSignal(section.Places[index])) index--;
        return Math.Max(0, index);
    }

    // The track stretches from the index up to the next signal a dispatcher controls, or the end of the section.
    private static List<TrackStretch> BlockFrom(TrainSection section, int index)
    {
        var block = new List<TrackStretch>();
        for (var i = index; i < section.TrackStretches.Count; i++)
        {
            block.Add(section.TrackStretches[i]);
            if (i + 1 < section.TrackStretches.Count && IsBlockSignal(section.Places[i + 1])) break;
        }
        return block;
    }

    private static bool IsBlockSignal(OperationPlace place) => place is SignalControlledPlace { ControlledBy: not null };

    // The trains run the track stretch in opposite directions: they enter it from different ends.
    private static bool IsOpposite(TrainSection section, TrainSection other, TrackStretch stretch) =>
        !Equals(EntryOf(section, stretch), EntryOf(other, stretch));

    private static OperationPlace? EntryOf(TrainSection section, TrackStretch stretch)
    {
        var index = IndexOf(section, stretch);
        return index >= 0 && index < section.Places.Count ? section.Places[index] : null;
    }

    private static int IndexOf(TrainSection section, TrackStretch stretch)
    {
        for (var i = 0; i < section.TrackStretches.Count; i++)
            if (section.TrackStretches[i].Equals(stretch)) return i;
        return -1;
    }

    private static bool IsSingleTrack(TrackStretch stretch) => stretch.Tracks.Count(track => !track.Direction.IsClosed) <= 1;

    // Negative when a freight train starts early.
    private TimeSpan StartDelayOf(Train train)
    {
        if (_startDelays.TryGetValue(train.Id, out var delay)) return delay;
        delay = train.IsFreight && settings.FreightMaxEarlyMinutes > 0 && _random.NextDouble() < settings.FreightEarlyChance
            ? -Minutes(_random.Next(1, settings.FreightMaxEarlyMinutes + 1))
            : DelayOf(_startDelays, train.Id, settings.DelayChance, settings.MaxDelayMinutes);
        _startDelays[train.Id] = delay;
        return delay;
    }

    private TimeSpan LineDelayOf(TrainSection section) =>
        DelayOf(_lineDelays, section.Id, settings.DelayChance / 2, (settings.MaxDelayMinutes + 1) / 2);

    // Drawn once for each train and each section, so it stays the same as time goes on.
    private TimeSpan DelayOf(Dictionary<int, TimeSpan> delays, int id, double chance, int maxMinutes)
    {
        if (delays.TryGetValue(id, out var delay)) return delay;
        delay = maxMinutes > 0 && _random.NextDouble() < chance ? Minutes(_random.Next(1, maxMinutes + 1)) : TimeSpan.Zero;
        delays[id] = delay;
        return delay;
    }

    private static TimeSpan Minutes(double minutes) => TimeSpan.FromMinutes(minutes);

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
