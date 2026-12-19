using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Data.Timetable;

/// <summary>The track of the layout, for showing where the trains are.</summary>
/// <param name="Topology">The places and the lines between them, where the planner has them. The ids of its locations are
/// those of the operation places, and the tracks of its places are the scheduled ones.</param>
/// <param name="Stretches">The timetable stretches with track, in the order they are to be shown.</param>
public sealed record LayoutMap(LayoutTopology Topology, IReadOnlyList<LayoutMapStretch> Stretches);
