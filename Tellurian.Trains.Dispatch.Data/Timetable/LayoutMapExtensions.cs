using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Models.Timetables;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;

namespace Tellurian.Trains.Dispatch.Data.Timetable;

internal static class LayoutMapExtensions
{
    extension(ModelTimetable timetable)
    {
        /// <summary>The model's topology diagram of the layout, with the timetable stretches that have track in it.</summary>
        internal LayoutMap? ToLayoutMap()
        {
            var diagram = TopologyDiagram.Build(timetable);
            if (diagram.Sections.Count == 0) return null;
            return new LayoutMap(
                [.. diagram.Nodes.Select(n => new LayoutMapPlace(n.LocationId, n.Signature, n.X, n.Y, n.LabelX, n.LabelY, n.LabelAnchor))],
                [.. diagram.Sections.Select(s => new LayoutMapTrack(s.FromLocationId, s.ToLocationId, s.Tracks, s.TimetableStretchIds))],
                [.. timetable.TimetableStretches
                    .Where(s => s.Stretches.Count > 0)
                    .OrderBy(s => s.Number.Length)
                    .ThenBy(s => s.Number, StringComparer.OrdinalIgnoreCase)
                    .Select(s => new LayoutMapStretch(s.Id, s.Number, s.Description, s.Color))],
                TopologyDiagram.FontSize);
        }
    }
}
