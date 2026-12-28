using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Timetables;
using Train = Tellurian.Trains.Dispatch.Trains.Train;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Puts what dispatching tells about the trains on the sections of a topology. What is outside the topology, as when only
// some timetable stretches are shown, is left out.
internal static class LayoutTopologyExtensionsForTrains
{
    extension(LayoutTopology topology)
    {
        // Every train on each section it uses, with its delay only where it is. Also which train each one in the content is.
        public (DiagramContent Content, IReadOnlyDictionary<DiagramTrain, Train> Trains, IReadOnlyDictionary<int, int> MinutesLate) ContentOf(IEnumerable<TrainPosition> positions, IEnumerable<TrackUse> uses)
        {
            var states = new Dictionary<TrackSection, SectionState>();
            var shown = new OrderedDictionary<(int TrainId, TrackSection Section), (Train Train, bool IsThere, int? Towards, int? ComesFrom)>();
            var used = uses.Select(use => (Use: use, Section: topology.SectionOf(use))).Where(use => use.Section is not null).ToList();
            foreach (var (use, section) in used) Use(use.Train, section!, use.IsOccupied, TowardsOf(use), (use as StationTrackUse)?.Previous?.Id);
            foreach (var lead in topology.LeadsOf([.. used.Select(use => (use.Use.Train.Id, use.Section!))])) states[lead] = SectionState.Reserved;
            var delays = new Dictionary<int, int>();
            foreach (var position in positions)
            {
                delays[position.Train.Id] = (int)(position.Delay ?? TimeSpan.Zero).TotalMinutes;
                // A train whose track is not known is shown on a free one.
                if (position is TrainAtPlace at && !shown.Any(train => train.Key.TrainId == at.Train.Id && train.Value.IsThere) && topology.FreeTrackAt(at.Place.Id, states) is { } free)
                    Use(at.Train, free, isThere: true, at.Next?.Id, at.Previous?.Id);
            }

            // A train that is to leave is told instead of one that has ended its run on the same track.
            var departing = shown.Where(train => train.Value is { IsThere: true, Towards: not null }).Select(train => train.Key.Section).ToHashSet();
            var trains = new OrderedDictionary<DiagramTrain, Train>(ReferenceEqualityComparer.Instance);
            foreach (var ((trainId, section), (train, isThere, towards, comesFrom)) in shown)
            {
                // Where another train is, only that one is told.
                if (!isThere && states[section] == SectionState.Occupied) continue;
                if (towards is null && departing.Contains(section)) continue;
                trains.Add(new($"{train.Identity.Number}", section)
                {
                    TowardsLocationId = towards,
                    ComesFromLocationId = comesFrom,
                    DelayMinutes = isThere ? delays.GetValueOrDefault(trainId) : 0,
                }, train);
            }
            return (new() { States = states, Trains = [.. trains.Keys] }, trains, delays);

            // Where a train is, is occupied also when it is cleared for that train or another.
            void Use(Train train, TrackSection section, bool isThere, int? towards, int? comesFrom)
            {
                var state = isThere ? SectionState.Occupied : SectionState.Reserved;
                if (state > states.GetValueOrDefault(section)) states[section] = state;
                var before = shown.GetValueOrDefault((train.Id, section));
                shown[(train.Id, section)] = (train, isThere || before.IsThere, towards ?? before.Towards, comesFrom ?? before.ComesFrom);
            }
        }

        // The track between the station tracks and the lines that the same train uses, or is cleared for, on both sides of it.
        private IEnumerable<TrackLeadSection> LeadsOf(IReadOnlyList<(int TrainId, TrackSection Section)> used) =>
            from train in used.GroupBy(use => use.TrainId, use => use.Section)
            from track in train.OfType<StationTrackSection>()
            from line in train.OfType<LineTrackSection>()
            where line.FromLocationId == track.LocationId || line.ToLocationId == track.LocationId
            from lead in topology.PathBetween(track, line) ?? []
            select lead;

        private TrackSection? SectionOf(TrackUse use) => use switch
        {
            StationTrackUse at => topology.TrackAt(at.Place.Id, at.Track.Number),
            LineTrackUse line => topology.LineBetween(line.From.Id, line.To.Id)?.TrackFrom(line.IsOnOtherTrack ? line.To.Id : line.From.Id),
        };

        private StationTrackSection? FreeTrackAt(int locationId, Dictionary<TrackSection, SectionState> states) =>
            topology.PlaceOf(locationId)?.Tracks.OrderBy(track => states.GetValueOrDefault(track)).FirstOrDefault();

        internal StationTrackSection? TrackAt(int locationId, string designation) =>
            topology.PlaceOf(locationId)?.Tracks.FirstOrDefault(track => track.Designation.Equals(designation, StringComparison.OrdinalIgnoreCase));
    }

    private static int? TowardsOf(TrackUse use) => use switch
    {
        StationTrackUse at => at.Next?.Id,
        LineTrackUse line => line.To.Id,
    };
}
