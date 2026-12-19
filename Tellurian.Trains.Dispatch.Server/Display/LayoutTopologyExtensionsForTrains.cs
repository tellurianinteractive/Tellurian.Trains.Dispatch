using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Puts what dispatching tells about the trains on the sections of a topology. What is outside the topology, as when only
// some timetable stretches are shown, is left out.
internal static class LayoutTopologyExtensionsForTrains
{
    extension(LayoutTopology topology)
    {
        public DiagramContent ContentOf(IEnumerable<TrainPosition> positions, IEnumerable<TrackUse> uses)
        {
            var states = new Dictionary<TrackSection, SectionState>();
            foreach (var use in uses)
            {
                if (topology.SectionOf(use) is { } section) Use(section, use.IsOccupied ? SectionState.Occupied : SectionState.Reserved);
            }
            var trains = new List<DiagramTrain>();
            foreach (var position in positions)
            {
                if (TrainOf(position) is not { } train) continue;
                trains.Add(train);
                Use(train.Section, SectionState.Occupied);
            }
            return new() { States = states, Trains = trains };

            // An occupied section is so also when it is cleared for another train.
            void Use(TrackSection section, SectionState state)
            {
                if (state > states.GetValueOrDefault(section)) states[section] = state;
            }

            DiagramTrain? TrainOf(TrainPosition position)
            {
                var (section, towards) = position switch
                {
                    TrainAtPlace at => (topology.SectionOf(at, states), at.Next?.Id),
                    TrainBetweenPlaces between => topology.SectionOf(between),
                };
                return section is null ? null : new($"{position.Train.Identity.Number}", section)
                {
                    TowardsLocationId = towards,
                    DelayMinutes = (int)(position.Delay ?? TimeSpan.Zero).TotalMinutes,
                };
            }
        }

        private TrackSection? SectionOf(TrackUse use) => use switch
        {
            StationTrackUse at => topology.TrackAt(at.Place.Id, at.Track.Number),
            LineTrackUse line => topology.LineBetween(line.From.Id, line.To.Id)?.TrackFrom(line.From.Id),
        };

        // A train whose track is not known is shown on a free one.
        private StationTrackSection? SectionOf(TrainAtPlace at, Dictionary<TrackSection, SectionState> states) =>
            (at.Track is { } track ? topology.TrackAt(at.Place.Id, track.Number) : null)
            ?? topology.PlaceOf(at.Place.Id)?.Tracks.OrderBy(t => states.GetValueOrDefault(t)).FirstOrDefault();

        // Midway among the lines shown, where the train runs through places no dispatcher marks.
        private (TrackSection? Section, int? Towards) SectionOf(TrainBetweenPlaces between)
        {
            var lines = between.Route.Zip(between.Route.Skip(1), (from, to) => (From: from, To: to, Line: topology.LineBetween(from.Id, to.Id)))
                .Where(leg => leg.Line is not null)
                .ToList();
            return lines.Count > 0 && lines[(lines.Count - 1) / 2] is var (from, to, line) ? (line!.TrackFrom(from.Id), to.Id) : (null, null);
        }

        private StationTrackSection? TrackAt(int locationId, string designation) =>
            topology.PlaceOf(locationId)?.Tracks.FirstOrDefault(track => track.Designation.Equals(designation, StringComparison.OrdinalIgnoreCase));
    }
}
