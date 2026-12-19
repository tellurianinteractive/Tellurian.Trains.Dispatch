using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Trains
{
    public record Train(Company Company, Identity Identity)
    {
        public int Id { get; set { field = value.OrNextId; } }

        public TrainState State { get; set { if (!isRevoke) PreviousState = field; field = value; } }

        /// <summary>
        /// The previous state of the train, used for undo operations.
        /// </summary>
        public TrainState? PreviousState { get; private set; }

        /// <summary>
        /// Maximum train length in meters.
        /// Used for meeting constraints - trains can only meet where both fit.
        /// Null means no constraint.
        /// </summary>
        public int? MaxLength { get; init; }

        /// <summary>
        /// True for a freight train: it carries cargo and no passengers, as its category in the timetable says.
        /// A freight train may run before its time where the line allows; a passenger train never departs early.
        /// </summary>
        public bool IsFreight { get; init; }

        /// <summary>
        /// The operating day (or session) this train runs on, starting with 1.
        /// A train that runs on several days is one <see cref="Train"/> per day, each with its own state.
        /// </summary>
        public int OperatingDay { get; init; } = 1;

        /// <summary>
        /// The identity of the driver duty that works the train from its start, so that its driver can be called when
        /// missing; null when not known.
        /// </summary>
        public string? DriverDuty { get; init; }

        /// <summary>
        /// Where the train starts its run, also beyond the places it is dispatched at; null when not known.
        /// </summary>
        public Layout.OperationPlace? Origin { get; init; }

        /// <summary>
        /// Where the train ends its run, its final destination, also beyond the places it is dispatched at; null when
        /// not known.
        /// </summary>
        public Layout.OperationPlace? Destination { get; init; }

        /// <summary>
        /// The run from <see cref="Origin"/> to the first place the train is dispatched at, in the order of travel; empty
        /// when it is dispatched from its start.
        /// </summary>
        public IReadOnlyList<UndispatchedStretch> RunBeforeDispatch { get; init; } = [];

        /// <summary>
        /// The run from the last place the train is dispatched at to <see cref="Destination"/>, in the order of travel;
        /// empty when it is dispatched to its end.
        /// </summary>
        public IReadOnlyList<UndispatchedStretch> RunAfterDispatch { get; init; } = [];

        /// <summary>
        /// The earlier trains of the same driver duty on the same operating day, when this train starts at a place
        /// without a dispatcher: no dispatcher checks its manning where it starts, so it is not manned by itself, but
        /// regarded as manned once the duty is manned on one of them. Empty when it starts at a station with a dispatcher, where the
        /// manning is checked again, in case the driver has not turned the pages of the duty.
        /// </summary>
        public IReadOnlyList<Train> EarlierInDuty { get; internal set; } = [];

        /// <summary>
        /// The next train of the same driver duty that day, when this train ends at a place without a dispatcher and the
        /// next train starts from there: it is usually canceled when this train is. Null otherwise.
        /// </summary>
        public Train? ReturnTrain { get; internal set; }

        /// <summary>
        /// The station the train is first dispatched from, when its first section departs from one; otherwise null.
        /// </summary>
        public Station? StartStation { get; internal set; }

        public void RevokeLastStateChange()
        {
            if (PreviousState is null) return;
            isRevoke = true;
            State = PreviousState.Value;
            PreviousState = null;
            isRevoke = false;
        }
        private bool isRevoke;
    }

    public static class TrainExtensions
    {
        extension(Train train)
        {
            public bool IsCanceled => train.State == TrainState.Canceled;
            public bool IsAborted => train.State == TrainState.Aborted;
            public bool IsCanceledOrAborted => train.IsCanceled || train.IsAborted;
            public bool IsNotCancelledOrAborted => train.State.IsNot([TrainState.Canceled, TrainState.Aborted]);
            public bool IsDispatchable => train.EffectiveState.IsIn([TrainState.Manned, TrainState.Running]);

            /// <summary>
            /// True when the train is planned but regarded as manned, because its duty is already manned on an earlier
            /// train (see <see cref="Train.EarlierInDuty"/>).
            /// </summary>
            public bool IsMannedByDuty =>
                train.State == TrainState.Planned &&
                train.EarlierInDuty.Any(t => t.State is TrainState.Manned or TrainState.Running or TrainState.Completed);

            /// <summary>
            /// True when the train is planned and starts at a station dispatched by phone, where no one checks its
            /// manning in the app: it is regarded as manned.
            /// </summary>
            public bool StartsByPhone =>
                train.State == TrainState.Planned && train.StartStation is { IsDispatchedByPhone: true };

            /// <summary>
            /// The train's state as dispatchers see it: <see cref="TrainState.Manned"/> when it is manned by its duty,
            /// or starts at a station dispatched by phone.
            /// </summary>
            public TrainState EffectiveState => train.IsMannedByDuty || train.StartsByPhone ? TrainState.Manned : train.State;

            /// <summary>
            /// The return trains following the train from places without a dispatcher, the return train's own included.
            /// </summary>
            public IEnumerable<Train> ReturnTrains
            {
                get
                {
                    for (var next = train.ReturnTrain; next is not null; next = next.ReturnTrain) yield return next;
                }
            }

            public IList<TrainStationCall> Calls(IEnumerable<TrainStationCall> allCalls) =>
                [.. allCalls
                .Where(c => c.Train.Id == train.Id)
                .OrderBy(c => c.SequenceNumber)];
        }
    }
}
