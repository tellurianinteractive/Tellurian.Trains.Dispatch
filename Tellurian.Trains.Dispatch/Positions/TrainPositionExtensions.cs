using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Positions;

/// <summary>
/// Where every active train is, from what dispatchers have marked.
/// </summary>
/// <remarks>
/// A train is active from when it is manned until some time after it has arrived at its final destination.
/// <list type="bullet">
/// <item>A train manned with an earlier train of its duty (<see cref="Train.EarlierInDuty"/>) is active when the train
/// before it in the duty has ended: until then its driver is on that train or an earlier one.</item>
/// <item>A train starting at a station dispatched by phone, whose manning no one marks, is active when it leaves.</item>
/// <item>A train canceled before it runs is not active; one canceled while it runs is so until it is cleared from the
/// line.</item>
/// <item>Where no one marks the arrival, as on a branch (<see cref="TrainSectionKind.OneDispatcherOutbound"/>) or at a
/// last station between stations dispatched by phone, the train is taken to arrive as late as it was last marked.</item>
/// <item>Beyond the places it is dispatched at (<see cref="Train.RunAfterDispatch"/>), the train is taken to run as
/// scheduled, as late as it was last marked. On its way to the first of them (<see cref="Train.RunBeforeDispatch"/>),
/// it runs as scheduled, or later when the train before it in the duty ended later than it was to leave.</item>
/// </list>
/// </remarks>
public static class TrainPositionExtensions
{
    extension(IBroker broker)
    {
        /// <summary>The position of every active train, in no particular order.</summary>
        /// <param name="now">The moment of operation, or null when the clock's time is not known: then a train is no
        /// longer active once it has arrived at its final destination.</param>
        /// <param name="activeAfterArrival">How long, in fast clock time, a train is active after it has arrived at its
        /// final destination.</param>
        public IReadOnlyList<TrainPosition> TrainPositionsAt(OperatingTime? now, TimeSpan activeAfterArrival)
        {
            var runs = broker.RunsAt(now);
            return [.. runs.Values.Select(run => run.PositionAmong(runs, activeAfterArrival)).OfType<TrainPosition>()];
        }

        /// <summary>
        /// The track every train uses: occupied where it is, and cleared for it ahead. The same track may be used more
        /// than once, as when a train stands where its departure is cleared.
        /// </summary>
        /// <remarks>
        /// When a departure is accepted, the line and the tracks at both ends are cleared. When the train departs, it
        /// leaves the track it stood on and occupies the line to the next signal a dispatcher controls; what is beyond is
        /// still cleared, to and with the track it arrives at. The tracks at places no dispatcher marks follow the line
        /// through them. A train canceled on the line has nothing cleared, and occupies only where it is.
        /// </remarks>
        /// <param name="now">As for the positions.</param>
        /// <param name="activeAfterArrival">As for the positions: so long a train occupies its last track.</param>
        public IReadOnlyList<TrackUse> TrackUsesAt(OperatingTime? now, TimeSpan activeAfterArrival)
        {
            var runs = broker.RunsAt(now);
            return [.. runs.Values.SelectMany(run => run.TrackUsesAmong(runs, activeAfterArrival))];
        }

        private Dictionary<int, TrainRun> RunsAt(OperatingTime? now) =>
            broker.TrainSections
                .GroupBy(section => section.Train.Id)
                .ToDictionary(train => train.Key, train => new TrainRun([.. train.OrderBy(s => s.Departure.SequenceNumber)], now, broker.ScheduleStartTime));
    }

    extension(TrainSection section)
    {
        /// <summary>
        /// The places from the last one the train was marked at in this section, the last signal a dispatcher controls
        /// that it has passed or else where it departed from, to the next one it will be marked at.
        /// </summary>
        public IReadOnlyList<OperationPlace> RouteToNextMarkedPlace
        {
            get
            {
                var places = section.Places;
                var from = Math.Min(section.CurrentTrackStretchIndex, places.Count - 2);
                while (from > 0 && !IsMarked(places[from])) from--;
                var to = section.CurrentTrackStretchIndex + 1;
                while (to < places.Count - 1 && !IsMarked(places[to])) to++;
                return [.. places.Skip(from).Take(to - from + 1)];

                static bool IsMarked(OperationPlace place) => place is SignalControlledPlace { ControlledBy: not null };
            }
        }
    }

    // A train's sections in the order it runs them, at a moment of operation.
    private sealed class TrainRun(IReadOnlyList<TrainSection> sections, OperatingTime? now, TimeSpan dayStart)
    {
        // The latest section the train has departed in; null before it has left its first place.
        private readonly TrainSection? _latest = sections.LastOrDefault(s => s.State is DispatchState.Departed or DispatchState.Arrived);

        private Train Train => sections[0].Train;

        private OperationPlace Destination => Train.Destination ?? sections[^1].To;

        private bool IsArrivalUnmarked => _latest is { Kind: TrainSectionKind.OneDispatcherOutbound, State: DispatchState.Arrived };

        // True when dispatchers have nothing more to mark for the train.
        private bool IsFullyMarked =>
            _latest is { State: DispatchState.Arrived } && sections.SkipWhile(s => s != _latest).Skip(1).All(s => s.IsOnlyByPhone);

        // When the train arrives at its final destination, once fully marked: when its arrival was marked, or else the
        // scheduled time plus how late it was last marked. Null when the clock's time was not known.
        private TimeSpan? FinalArrival => ScheduledEnd + LatenessWhenLastMarked;

        private TimeSpan ScheduledEnd => Train.RunAfterDispatch is [.., var last] ? InPeriod(last.Arrival) : sections[^1].ScheduledArrivalInPeriod(dayStart);

        // Negative when early; null before the train has departed, and when the clock's time was not known.
        private TimeSpan? LatenessWhenLastMarked
        {
            get
            {
                if (_latest is null) return null;
                var (marked, scheduled) = IsArrivalUnmarked
                    ? (_latest.Departure.DepartedAt, _latest.ScheduledDepartureInPeriod(dayStart))
                    : (_latest.Arrival.ArrivedAt, _latest.ScheduledArrivalInPeriod(dayStart));
                return marked - scheduled;
            }
        }

        // True when the train has arrived at its final destination, also when it cannot be told when.
        private bool HasEnded => IsFullyMarked && !(now?.InPeriod(dayStart) < FinalArrival);

        private bool IsActiveAfterArrival(TimeSpan activeAfterArrival) =>
            now?.InPeriod(dayStart) - FinalArrival is { } sinceArrival && sinceArrival <= activeAfterArrival;

        public TrainPosition? PositionAmong(IReadOnlyDictionary<int, TrainRun> runs, TimeSpan activeAfterArrival)
        {
            if (_latest is { State: DispatchState.Departed }) return Between(_latest.RouteToNextMarkedPlace);
            if (Train.IsCanceledOrAborted) return null;
            if (UndispatchedPositionAmong(runs) is { } undispatched) return undispatched;
            if (_latest is null) return IsMannedAmong(runs) ? AtStart : null;
            if (HasEnded) return IsActiveAfterArrival(activeAfterArrival) ? AtEnd(_latest) : null;
            if (IsArrivalUnmarked) return Between(_latest.Places);
            var next = sections.SkipWhile(s => s != _latest).Skip(1).FirstOrDefault();
            return At(_latest.To, next?.Departure.DepartureTrack ?? _latest.Arrival.Track, next?.DepartureDelayAt(now, dayStart)) with { Next = next is null ? null : NextPlaceIn(next), Previous = LastPlaceIn(_latest) };
        }

        // Where the train is before it is dispatched or after; null when it is not there, or still stands where it starts.
        private TrainPosition? UndispatchedPositionAmong(IReadOnlyDictionary<int, TrainRun> runs)
        {
            if (now?.InPeriod(dayStart) is not { } moment || Train.IsCanceledOrAborted) return null;
            if (_latest is null)
                return Train.RunBeforeDispatch.Count > 0 && IsMannedAmong(runs) ? PositionAlong(Train.RunBeforeDispatch, moment, LatenessAtStartAmong(runs), NextPlaceIn(sections[0])) : null;
            if (Train.RunAfterDispatch.Count == 0 || !IsFullyMarked || HasEnded || LatenessWhenLastMarked is not { } lateness) return null;
            if (PositionAlong(Train.RunAfterDispatch, moment, lateness, null) is { } position) return position;
            return moment < sections[^1].ScheduledArrivalInPeriod(dayStart) + lateness ? null
                : At(sections[^1].To, sections[^1].Arrival.Track, lateness) with { Next = Train.RunAfterDispatch[0].To, Previous = LastPlaceIn(sections[^1]) };
        }

        // Null before the train has left the first place.
        private TrainPosition? PositionAlong(IReadOnlyList<UndispatchedStretch> run, TimeSpan moment, TimeSpan lateness, OperationPlace? nextAfterRun)
        {
            var departed = run.TakeWhile(stretch => InPeriod(stretch.Departure) + lateness <= moment).ToList();
            if (departed is not [.., var latest]) return null;
            if (moment < InPeriod(latest.Arrival) + lateness) return Between([latest.From, latest.To], lateness);
            var at = At(latest.To, latest.ToTrack, lateness) with { Next = departed.Count < run.Count ? run[departed.Count].To : nextAfterRun, Previous = latest.From };
            return at;
        }

        // Late when the train before it in the duty ended after this one was to leave.
        private TimeSpan LatenessAtStartAmong(IReadOnlyDictionary<int, TrainRun> runs) =>
            BeforeInDutyAmong(runs)?.FinalArrival - InPeriod(Train.RunBeforeDispatch[0].Departure) is { } late && late > TimeSpan.Zero ? late : TimeSpan.Zero;

        private TrainRun? BeforeInDutyAmong(IReadOnlyDictionary<int, TrainRun> runs) =>
            Train.EarlierInDuty.LastOrDefault(earlier => earlier.IsNotCancelledOrAborted) is { } before ? runs.GetValueOrDefault(before.Id) : null;

        private TimeSpan InPeriod(TimeSpan scheduled) => scheduled.InPeriod(Train.OperatingDay, dayStart);

        public IEnumerable<TrackUse> TrackUsesAmong(IReadOnlyDictionary<int, TrainRun> runs, TimeSpan activeAfterArrival)
        {
            var occupied = PositionAmong(runs, activeAfterArrival) switch
            {
                TrainAtPlace { Track: { } track } at => [new StationTrackUse(Train, true, at.Place, track) { Next = at.Next, Previous = at.Previous }],
                TrainBetweenPlaces between when UndispatchedPositionAmong(runs) is not null => [new LineTrackUse(Train, true, between.From, between.To)],
                TrainBetweenPlaces between => UsesOnLine(_latest!, between.Route),
                _ => [],
            };
            return Train.IsCanceledOrAborted ? occupied : [.. occupied, .. sections.Where(s => s.State == DispatchState.Accepted).SelectMany(UsesWhenAccepted)];
        }

        private IEnumerable<TrackUse> UsesWhenAccepted(TrainSection section) =>
        [
            new StationTrackUse(Train, false, section.From, section.Departure.DepartureTrack) { Next = NextPlaceIn(section) },
            .. UsesAlong(section, section.Places, isOccupied: false),
            ArrivalTrackOf(section),
        ];

        private StationTrackUse ArrivalTrackOf(TrainSection section) =>
            new(Train, false, section.To, section.Arrival.Track)
            {
                Next = sections.SkipWhile(s => s != section).Skip(1).FirstOrDefault() is { } next ? NextPlaceIn(next) : null,
                Previous = LastPlaceIn(section),
            };

        // The route occupied, and what is cleared beyond it to where the train arrives.
        private IEnumerable<TrackUse> UsesOnLine(TrainSection section, IReadOnlyList<OperationPlace> route)
        {
            var occupied = UsesAlong(section, route, isOccupied: true);
            if (Train.IsCanceledOrAborted) return occupied;
            var ahead = section.Places.Skip(section.CurrentTrackStretchIndex + 1).SkipWhile(place => !place.Equals(route[^1])).ToList();
            return
            [
                .. occupied,
                .. ahead.Count > 1 ? PassedTrackAt(section, ahead[0], isOccupied: false) : [],
                .. UsesAlong(section, ahead, isOccupied: false),
                ArrivalTrackOf(section),
            ];
        }

        // The line through the places, and the tracks at those between the first and the last.
        private IEnumerable<TrackUse> UsesAlong(TrainSection section, IReadOnlyList<OperationPlace> places, bool isOccupied) =>
        [
            .. places.Zip(places.Skip(1), (from, to) => new LineTrackUse(Train, isOccupied, from, to) { IsOnOtherTrack = section.IsOnOtherTrack }),
            .. places.Skip(1).SkipLast(1).SelectMany(place => PassedTrackAt(section, place, isOccupied)),
        ];

        private IEnumerable<TrackUse> PassedTrackAt(TrainSection section, OperationPlace place, bool isOccupied) =>
            section.PassedTracks.TryGetValue(place.Id, out var track) ? 
                [
                    new StationTrackUse(Train, isOccupied, place, track)
                    {
                        Next = section.Places.SkipWhile(p => !p.Equals(place)).Skip(1).FirstOrDefault(),
                    },
                ] : [];

        private TrainAtPlace AtEnd(TrainSection latest)
        {
            var delay = latest.ArrivalDelayAt(now, dayStart);
            return Train.RunAfterDispatch is [.., var last]
                ? At(last.To, last.ToTrack, delay) with { Previous = last.From }
                : At(sections[^1].To, sections[^1].Arrival.Track, delay) with { Previous = LastPlaceIn(sections[^1]) };
        }

        // A train may start before the first place it is dispatched at.
        private TrainAtPlace AtStart
        {
            get
            {
                var first = sections[0];
                var firstStretch = Train.RunBeforeDispatch is [var stretch, ..] ? stretch : null;
                var isDispatched = Train.Origin is null || Train.Origin.Equals(first.From);
                return At(Train.Origin ?? first.From, isDispatched ? first.Departure.DepartureTrack : firstStretch?.FromTrack, first.DepartureDelayAt(now, dayStart)) with
                {
                    Next = isDispatched ? NextPlaceIn(first) : firstStretch?.To ?? first.From,
                };
            }
        }

        // The first place the train comes to in the section, after the one it departs from.
        private static OperationPlace NextPlaceIn(TrainSection section) => section.Places.Count > 1 ? section.Places[1] : section.To;

        // The last place the train passes in the section, before the one it arrives at.
        private static OperationPlace LastPlaceIn(TrainSection section) => section.Places.Count > 1 ? section.Places[^2] : section.From;

        private bool IsMannedAmong(IReadOnlyDictionary<int, TrainRun> runs) =>
            Train.State is TrainState.Manned or TrainState.Running ||
            Train.IsMannedByDuty &&
            BeforeInDutyAmong(runs) is { HasEnded: true };

        private TrainAtPlace At(OperationPlace place, StationTrack? track, TimeSpan? delay) =>
            new() { Train = Train, Destination = Destination, Delay = delay, Place = place, Track = track };

        private TrainBetweenPlaces Between(IReadOnlyList<OperationPlace> route) => Between(route, _latest?.ArrivalDelayAt(now, dayStart));

        private TrainBetweenPlaces Between(IReadOnlyList<OperationPlace> route, TimeSpan? delay) =>
            new() { Train = Train, Destination = Destination, Delay = delay, Route = route };
    }
}
