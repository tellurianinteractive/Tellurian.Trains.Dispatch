using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;


namespace Tellurian.Trains.Dispatch;

public static class TrainSectionExtensions
{
    extension(TrainSection trainSection)
    {
        /// <summary>The place the train departs from in this section.</summary>
        public OperationPlace From => trainSection.Departure.At;
        /// <summary>The place the train arrives at, or leaves the dispatch stretch at, in this section.</summary>
        public OperationPlace To => trainSection.Arrival.At;
        public StretchDirection TrainDirection => trainSection.StretchDirection?.Direction ?? StretchDirection.Forward;
        internal Train Train => trainSection.Departure.Train;
        public bool IsFirst => trainSection.Previous is null;
        public bool IsLast => trainSection.Arrival.IsDeparture == false;
        public bool IsUnmanned => trainSection.Train.State < TrainState.Manned;
        public bool IsVisibleForDispatcher => trainSection.State != DispatchState.Arrived;

        /// <summary>
        /// True while the section still has dispatching to be done: it is visible, and its train is not canceled or
        /// aborted before departing. A train canceled or aborted after departing is still to be cleared from the line.
        /// A section no one marks, between stations dispatched by phone, is never awaiting dispatch.
        /// </summary>
        public bool IsAwaitingDispatch =>
            trainSection.IsVisibleForDispatcher &&
            !trainSection.IsOnlyByPhone &&
            !(trainSection.Train.IsCanceledOrAborted && trainSection.State < DispatchState.Departed);

        /// <summary>The scheduled departure in the whole period of operating days, see <see cref="Utilities.UtilityExtensions"/>.</summary>
        public TimeSpan ScheduledDepartureInPeriod(TimeSpan dayStart) =>
            trainSection.Departure.Scheduled.DepartureTime.InPeriod(trainSection.Train.OperatingDay, dayStart);

        /// <summary>The scheduled arrival in the whole period of operating days, see <see cref="Utilities.UtilityExtensions"/>.</summary>
        public TimeSpan ScheduledArrivalInPeriod(TimeSpan dayStart) =>
            trainSection.Arrival.Scheduled.ArrivalTime.InPeriod(trainSection.Train.OperatingDay, dayStart);

        /// <summary>
        /// True when the section is a delayed arrival at <paramref name="now"/>; see <see cref="IsDelayedDepartureAt"/>.
        /// </summary>
        public bool IsDelayedArrivalAt(OperatingTime now, TimeSpan dayStart) =>
            trainSection.IsDelayed(trainSection.ScheduledArrivalInPeriod(dayStart), now, dayStart);

        /// <summary>
        /// True when the section is a delayed departure at <paramref name="now"/>: its scheduled time has passed and it is
        /// still to be dispatched, whatever its operating day, so that operation can continue around the clock.
        /// </summary>
        public bool IsDelayedDepartureAt(OperatingTime now, TimeSpan dayStart) =>
            trainSection.IsDelayed(trainSection.ScheduledDepartureInPeriod(dayStart), now, dayStart);

        private bool IsDelayed(TimeSpan scheduled, OperatingTime now, TimeSpan dayStart) =>
            scheduled < now.InPeriod(dayStart) && trainSection.IsAwaitingDispatch;

        /// <summary>
        /// How late the train departs in this section: once departed, by the time it was marked as departed; before
        /// that, the most of how long its scheduled departure has passed <paramref name="now"/>, and how late it will be
        /// ready to leave, arriving late from the section before (less the time it was to stand at the station).
        /// Negative when it departed early; null when it is not known, such as before the train is late.
        /// </summary>
        /// <param name="now">The moment of operation, or null when the clock's time is not known.</param>
        /// <param name="dayStart">The fast clock time each operating day starts at.</param>
        public TimeSpan? DepartureDelayAt(OperatingTime? now, TimeSpan dayStart)
        {
            var scheduled = trainSection.ScheduledDepartureInPeriod(dayStart);
            if (trainSection.Departure.DepartedAt is { } departed) return departed - scheduled;
            if (trainSection.State >= DispatchState.Departed || !trainSection.IsAwaitingDispatch) return null;
            var fromBefore = trainSection.Previous is { } previous && previous.ArrivalDelayAt(now, dayStart) is { } arrivalDelay
                ? arrivalDelay - (scheduled - previous.ScheduledArrivalInPeriod(dayStart))
                : (TimeSpan?)null;
            return Latest(Overdue(scheduled, now, dayStart), fromBefore is { } late && late > TimeSpan.Zero ? late : null);
        }

        /// <summary>
        /// How late the train arrives in this section: once arrived, by the time it was marked as arrived; before that,
        /// the most of how late it departed (or will depart) and how long its scheduled arrival has passed
        /// <paramref name="now"/>. Negative when it arrived early; null when it is not known.
        /// </summary>
        /// <param name="now">The moment of operation, or null when the clock's time is not known.</param>
        /// <param name="dayStart">The fast clock time each operating day starts at.</param>
        public TimeSpan? ArrivalDelayAt(OperatingTime? now, TimeSpan dayStart)
        {
            var scheduled = trainSection.ScheduledArrivalInPeriod(dayStart);
            if (trainSection.Arrival.ArrivedAt is { } arrived) return arrived - scheduled;
            var overdue = trainSection.IsAwaitingDispatch ? Overdue(scheduled, now, dayStart) : null;
            return Latest(trainSection.DepartureDelayAt(now, dayStart), overdue);
        }

        /// <summary>
        /// The dispatcher at the train's start, who mans and cancels it: for its first section, the dispatcher of the
        /// station it starts at, or, where it starts at a place without a dispatcher, the dispatcher who lets it go
        /// (departs it, or accepts it when the driver calls). Where it starts at a station dispatched by phone, the
        /// dispatcher with a tablet at the other end of the line, who only cancels it: its manning is not checked
        /// (<see cref="Train.StartsByPhone"/>). Null for a later section.
        /// </summary>
        public IDispatcher? StartDispatcher =>
            !trainSection.IsFirst ? null :
            trainSection.Departure.At is Station { IsDispatchedByPhone: true } ? trainSection.TabletDispatcher :
            trainSection.Departure.At is Station { Dispatcher: { } atStart } ? atStart :
            trainSection.DepartingDispatcher ?? trainSection.AcceptingDispatcher;

        /// <summary>
        /// Where a running train last departed from, in an earlier section, while it is still to depart in this one;
        /// null otherwise.
        /// </summary>
        public OperationPlace? LastDepartedFrom
        {
            get
            {
                if (trainSection.Train.State != TrainState.Running || trainSection.State is DispatchState.Departed or DispatchState.Arrived) return null;
                for (var earlier = trainSection.Previous; earlier is not null; earlier = earlier.Previous)
                    if (earlier.State is DispatchState.Departed or DispatchState.Arrived) return earlier.From;
                return null;
            }
        }

        /// <summary>
        /// True if Previous section has departed or arrived, allowing dispatch actions on this section.
        /// Always true for the first section (no previous), and after a section no one marks, such as between two
        /// stations dispatched by phone (<see cref="TrainSection.IsOnlyByPhone"/>): the phone call tells.
        /// </summary>
        public bool IsPreviousDeparted =>
            trainSection.Previous is null ||
            trainSection.Previous.State >= DispatchState.Departed ||
            trainSection.Previous.IsOnlyByPhone;

        /// <summary>
        /// True when the train is at the place it departs from: it starts there, or is marked as arrived there, or no one
        /// marks its arrival.
        /// </summary>
        internal bool IsPreviousArrived =>
            trainSection.Previous is null ||
            trainSection.Previous.State >= DispatchState.Arrived ||
            trainSection.Previous.IsOnlyByPhone;

        /// <summary>
        /// True when the train could depart without a request, if the dispatchers at both ends agree on it: on double track
        /// all the way, where only one of them sends trains on each track. A train that starts along the line is always
        /// requested, since it joins the track the dispatcher at the other end sends trains on.
        /// </summary>
        public bool CanBeWithoutRequest =>
            trainSection.Kind is TrainSectionKind.Normal or TrainSectionKind.Leaving &&
            trainSection.FromStation is not null && trainSection.ToStation is not null &&
            !trainSection.IsByPhone &&
            trainSection.IsOnDoubleTrack;

        /// <summary>
        /// True when the line of the section has room for the train: always, except on a line to a station dispatched
        /// by phone, where only one train at a time may be accepted or on its way between the two stations, and on a
        /// double track one in each direction. The other station cannot see the line, so the next train waits until
        /// the last one is marked as arrived.
        /// </summary>
        public bool HasRoomAmong(IEnumerable<TrainSection> sections) =>
            !trainSection.IsByPhone ||
            !sections.Any(other =>
                other.Id != trainSection.Id &&
                other.State is DispatchState.Accepted or DispatchState.Departed &&
                other.IsOnSameLineAs(trainSection) &&
                (!trainSection.IsOnDoubleTrack || other.FromStation?.Id == trainSection.FromStation?.Id));

        /// <summary>
        /// True when the sections are cleared between the same two stations, in either direction.
        /// </summary>
        public bool IsOnSameLineAs(TrainSection other) =>
            trainSection.FromStation is { } from && trainSection.ToStation is { } to &&
            other.FromStation is { } otherFrom && other.ToStation is { } otherTo &&
            (from.Id == otherFrom.Id && to.Id == otherTo.Id || from.Id == otherTo.Id && to.Id == otherFrom.Id);

        /// <summary>
        /// True when every track stretch of the section has more than one open track.
        /// </summary>
        public bool IsOnDoubleTrack =>
            trainSection.TrackStretches.Count > 0 &&
            trainSection.TrackStretches.All(stretch => stretch.Tracks.Count(track => !track.Direction.IsClosed) > 1);

        /// <summary>
        /// The other end of the section, seen from the station: the station of the dispatcher at the other end,
        /// or the place the train runs to or comes from where that end has no dispatcher (such as a branch).
        /// Null when the station's dispatcher has no part at either end of the section.
        /// </summary>
        public OperationPlace? NeighbourOf(Station station) =>
            trainSection.FromStation?.Id == station.Id ? trainSection.ToStation ?? trainSection.To :
            trainSection.ToStation?.Id == station.Id ? trainSection.FromStation ?? trainSection.From :
            null;

        /// <summary>
        /// The place next to the station on the train's way, when the train departs from or arrives at the station
        /// in this section; otherwise null. Without known track stretches, it is the other end of the section.
        /// </summary>
        public OperationPlace? PlaceNextTo(Station station)
        {
            var places = trainSection.Places;
            if (places.Count < 2) return null;
            if (places[0].Id == station.Id) return places[1];
            if (places[^1].Id == station.Id) return places[^2];
            return null;
        }

    }

    // How long a scheduled time has passed now; null before it has.
    private static TimeSpan? Overdue(TimeSpan scheduled, OperatingTime? now, TimeSpan dayStart) =>
        now?.InPeriod(dayStart) - scheduled is { } overdue && overdue > TimeSpan.Zero ? overdue : null;

    private static TimeSpan? Latest(TimeSpan? one, TimeSpan? other) =>
        one is null ? other : other is null ? one : one > other ? one : other;
}
