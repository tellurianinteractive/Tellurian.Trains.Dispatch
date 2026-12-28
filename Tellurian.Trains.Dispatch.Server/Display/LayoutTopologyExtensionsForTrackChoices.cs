using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Which station tracks a train can have, as the layout drawing has them joined.
internal static class LayoutTopologyExtensionsForTrackChoices
{
    extension(LayoutTopology topology)
    {
        // Whether the drawing shows that a train can't get between a track and the line it arrives or departs by. Where the
        // drawing doesn't tell, the dispatcher is not warned.
        public bool IsKnownUnreachable(TrainSection section, bool isArrival, string track)
        {
            if (section.Places is not [var first, var second, ..]) return false;
            var (place, next) = isArrival ? (section.Places[^1], section.Places[^2]) : (first, second);
            if (topology.TrackAt(place.Id, track) is not { } stationTrack || topology.LineBetween(place.Id, next.Id) is not { } line) return false;
            var comesFrom = isArrival ? next.Id : place.Id;
            var goesTo = isArrival ? place.Id : next.Id;
            return topology.IsReachable(stationTrack, line.TrackFrom(section.IsOnOtherTrack ? goesTo : comesFrom)) == false;
        }
    }
}
