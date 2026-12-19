using Tellurian.Trains.Models.Timetables;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;

namespace Tellurian.Trains.Dispatch.Data.Timetable;

internal static class LayoutMapExtensions
{
    extension(ModelTimetable timetable)
    {
        internal LayoutMap? ToLayoutMap()
        {
            var topology = timetable.WithScheduledTracksOnly(timetable.ToLayoutTopology());
            return topology.Lines.Count == 0 ? null : new LayoutMap(topology,
                [.. timetable.TimetableStretches
                    .Where(s => s.Stretches.Count > 0)
                    .OrderBy(s => s.Number.Length)
                    .ThenBy(s => s.Number, StringComparer.OrdinalIgnoreCase)
                    .Select(s => new LayoutMapStretch(s.Id, s.Number, s.Description, s.Color))]);
        }

        // Trains are dispatched on the scheduled tracks only. A place without any keeps all its tracks, so that a train
        // there is seen.
        private LayoutTopology WithScheduledTracksOnly(LayoutTopology topology)
        {
            var scheduled = timetable.Layout.OperationLocations
                .SelectMany(location => location.Tracks.Where(track => track.IsScheduled).Select(track => (location.Id, track.Id)))
                .ToHashSet();
            return topology with { Places = [.. topology.Places.Select(WithScheduledTracks)] };

            TopologyPlace WithScheduledTracks(TopologyPlace place) =>
                place.Tracks.Where(track => scheduled.Contains((track.LocationId, track.StationTrackId))).ToList() is { Count: > 0 } tracks
                    ? place with { Tracks = tracks }
                    : place;
        }
    }
}
