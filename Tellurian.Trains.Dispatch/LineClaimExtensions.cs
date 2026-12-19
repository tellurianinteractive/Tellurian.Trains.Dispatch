using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// Who has a track of the line: a train has it from when it is requested until it has left it. Meanwhile no other train may be
/// requested for it, or let out on it, as far as to the first signal a dispatcher controls: there it can wait, behind the
/// other or at a junction. Without such signals, that is all the way to where the section ends.
/// </summary>
/// <remarks>
/// On double track each direction has its own track, the one on the traffic side, so that trains may meet; a train
/// requested on the other track (<see cref="DispatchAction.RequestOtherTrack"/>) has that one instead. A train on its way
/// leaves the track behind it at each signal a dispatcher controls, so that the next one the same way may follow.
/// </remarks>
public static class LineClaimExtensions
{
    extension(TrainSection section)
    {
        /// <summary>True when the line has double track somewhere, so that the train can use the other track there.</summary>
        public bool HasOtherTrack => section.TrackStretches.Any(stretch => !IsSingleTrack(stretch));

        /// <summary>
        /// True when the other track is the left one in the train's direction, as where trains keep to the right; false
        /// when it is the right one.
        /// </summary>
        public bool IsOtherTrackLeft => section.TrackStretches.FirstOrDefault(stretch => !IsSingleTrack(stretch)) is { IsLeftHandTraffic: false };

        /// <summary>
        /// The section of another train that has the track of the line this train needs; null when the track is free.
        /// </summary>
        /// <param name="sections">All train sections.</param>
        /// <param name="onOtherTrack">True for the other track of double track than the one for the train's direction.</param>
        /// <param name="isRequested">True when this train is already requested: then only a train accepted or on its way
        /// is in its way, not one that is requested too.</param>
        public TrainSection? LineTakenBy(IEnumerable<TrainSection> sections, bool onOtherTrack = false, bool isRequested = false)
        {
            if (section.TrackStretches.Count == 0) return null;
            return sections.FirstOrDefault(other =>
                HasLine(other, isRequested) &&
                other.Train.Id != section.Train.Id &&
                IsInTheWay(section, onOtherTrack, other));
        }
    }

    private static bool HasLine(TrainSection other, bool isRequested) => other.State switch
    {
        DispatchState.Departed => true,
        DispatchState.Accepted => other.Train.IsNotCancelledOrAborted,
        DispatchState.Requested => !isRequested && other.Train.IsNotCancelledOrAborted,
        _ => false,
    };

    // The other train has the track somewhere before the first signal this train comes to. Beyond a signal it can wait for the
    // other: following it, or at a junction.
    private static bool IsInTheWay(TrainSection section, bool onOtherTrack, TrainSection other)
    {
        for (var i = other.State == DispatchState.Departed ? other.CurrentBlockStart : 0; i < other.TrackStretches.Count; i++)
        {
            var stretch = other.TrackStretches[i];
            var index = section.IndexOf(stretch);
            if (index < 0 || index >= section.FirstBlockLength) continue;
            var isSameWay = Equals(section.Places[index], other.Places[i]);
            if (IsSingleTrack(stretch) || isSameWay == (onOtherTrack == other.IsOnOtherTrack)) return true;
        }
        return false;
    }

    private static bool IsSingleTrack(TrackStretch stretch) => stretch.Tracks.Count(track => !track.Direction.IsClosed) <= 1;

    extension(TrainSection section)
    {
        private int IndexOf(TrackStretch stretch)
        {
            for (var i = 0; i < section.TrackStretches.Count; i++)
                if (section.TrackStretches[i].Equals(stretch)) return i;
            return -1;
        }

        // The first track stretch of the block the train is in.
        private int CurrentBlockStart
        {
            get
            {
                var index = Math.Min(section.CurrentTrackStretchIndex, section.TrackStretches.Count - 1);
                while (index > 0 && !IsBlockSignal(section.Places[index])) index--;
                return index;
            }
        }

        // How many track stretches there are to the first signal, or to the end.
        private int FirstBlockLength
        {
            get
            {
                var length = 1;
                while (length < section.TrackStretches.Count && !IsBlockSignal(section.Places[length])) length++;
                return length;
            }
        }
    }

    private static bool IsBlockSignal(OperationPlace place) => place is SignalControlledPlace { ControlledBy: not null };
}
