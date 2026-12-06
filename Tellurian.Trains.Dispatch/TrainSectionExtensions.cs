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
        /// </summary>
        public bool IsAwaitingDispatch =>
            trainSection.IsVisibleForDispatcher &&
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
        /// The dispatcher at the train's start, who mans and cancels it: for its first section, the dispatcher of the
        /// station it starts at, or, where it starts at a place without a dispatcher, the dispatcher who lets it go
        /// (departs it, or accepts it when the driver calls). Null for a later section.
        /// </summary>
        public IDispatcher? StartDispatcher =>
            !trainSection.IsFirst ? null :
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
        /// Always true for the first section (no previous).
        /// </summary>
        public bool IsPreviousDeparted =>
            trainSection.Previous is null ||
            trainSection.Previous.State >= DispatchState.Departed;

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
}
