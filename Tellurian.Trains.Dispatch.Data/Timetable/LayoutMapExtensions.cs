using Tellurian.Trains.Models.Timetables;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;

namespace Tellurian.Trains.Dispatch.Data.Timetable;

internal static class LayoutMapExtensions
{
    extension(ModelTimetable timetable)
    {
        internal LayoutMap? ToLayoutMap()
        {
            var topology = timetable.ToLayoutTopology();
            return topology.Lines.Count == 0 ? null : new LayoutMap(topology,
                [.. timetable.TimetableStretches
                    .Where(s => s.Stretches.Count > 0)
                    .OrderBy(s => s.Number.Length)
                    .ThenBy(s => s.Number, StringComparer.OrdinalIgnoreCase)
                    .Select(s => new LayoutMapStretch(s.Id, s.Number, s.Description, s.Color))]);
        }
    }
}
