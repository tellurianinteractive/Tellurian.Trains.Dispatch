namespace Tellurian.Trains.Dispatch.Layout;

/// <summary>The track between two neighbouring places in a <see cref="LayoutMap"/>.</summary>
/// <param name="FromPlaceId">The id of the place at one end.</param>
/// <param name="ToPlaceId">The id of the place at the other end.</param>
/// <param name="TracksCount">How many parallel tracks there are.</param>
/// <param name="StretchIds">The ids of the timetable stretches running over it; empty when none does.</param>
public sealed record LayoutMapTrack(int FromPlaceId, int ToPlaceId, int TracksCount, IReadOnlyList<int> StretchIds);
