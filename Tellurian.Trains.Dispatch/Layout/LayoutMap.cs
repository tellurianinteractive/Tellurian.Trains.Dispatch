namespace Tellurian.Trains.Dispatch.Layout;

/// <summary>
/// The layout drawn as a schematic: where each place is, the track between them, and the timetable stretches running over
/// it. Coordinates are in drawing units, with y downwards as in SVG, and may be negative.
/// </summary>
/// <param name="Places">The places, each once.</param>
/// <param name="Tracks">The track between neighbouring places, each piece once.</param>
/// <param name="Stretches">The timetable stretches, in the order they are to be shown.</param>
/// <param name="FontSize">The size signatures are drawn at, which the places of their labels are made for.</param>
public sealed record LayoutMap(
    IReadOnlyList<LayoutMapPlace> Places,
    IReadOnlyList<LayoutMapTrack> Tracks,
    IReadOnlyList<LayoutMapStretch> Stretches,
    double FontSize);
