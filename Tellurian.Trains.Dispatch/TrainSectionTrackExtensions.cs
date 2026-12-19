using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// Who can give a train another track than the planned one, where it arrives and where it departs.
/// </summary>
public static class TrainSectionTrackExtensions
{
    extension(TrainSection section)
    {
        /// <summary>
        /// The dispatcher who can change the track the train arrives at in this section, until it has arrived: the one of the
        /// station, or who works the place from afar. Null when nobody can, or there is no other track.
        /// </summary>
        public IDispatcher? ArrivalTrackDispatcher =>
            section.State is DispatchState.Arrived or DispatchState.Canceled || section.Train.IsCanceledOrAborted ? null
            : DispatcherOf(section.To, section.ArrivalDispatcher);

        /// <summary>
        /// The dispatcher who can change the track the train departs from in this section, until it has departed; as for
        /// <see cref="ArrivalTrackDispatcher"/>.
        /// </summary>
        public IDispatcher? DepartureTrackDispatcher =>
            section.State is DispatchState.Departed or DispatchState.Arrived or DispatchState.Canceled || section.Train.IsCanceledOrAborted ? null
            : DispatcherOf(section.From, section.DepartureDispatcher);
    }

    private static IDispatcher? DispatcherOf(OperationPlace place, IDispatcher? dispatcherInSection)
    {
        if (place.Tracks.Count < 2) return null;
        var dispatcher = place switch
        {
            Station station => station.Dispatcher,
            SignalControlledPlace { ControlledBy: { } controller } => controller,
            { IsWorkedByTrainController: true } => dispatcherInSection,
            _ => null,
        };
        return dispatcher.IsByPhone ? null : dispatcher;
    }
}
