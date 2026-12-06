using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The directions trains run in at a station. A direction is the line out of the station, named by the place next
/// to the station on it. Trains to or from different dispatchers over a shared stretch run in the same direction:
/// with A–B–C and A–B–D through a junction B, the trains between A and C and between A and D are both in direction B.
/// </summary>
/// <remarks>
/// A train that starts or ends at a place along the line without a dispatcher, and so never departs from or arrives
/// at the station in its section, runs in the direction of the dispatcher at the other end of the line.
/// </remarks>
public sealed class StationDirections
{
    private readonly Station _station;
    private readonly Dictionary<int, OperationPlace> _directionByNeighbourId = [];
    private readonly Dictionary<int, ExitSide> _sideByDirectionId = [];
    private readonly Dictionary<int, double> _distanceByPlaceId = [];

    /// <summary>
    /// Learns the directions at the station from the sections the train runs on.
    /// </summary>
    /// <param name="station">The station seen from.</param>
    /// <param name="sections">All sections, so that each neighbour's direction is known.</param>
    public StationDirections(Station station, IEnumerable<TrainSection> sections)
    {
        ArgumentNullException.ThrowIfNull(station);
        ArgumentNullException.ThrowIfNull(sections);
        _station = station;
        foreach (var section in sections.Where(s => s.TrackStretches.Count > 0))
        {
            if (section.NeighbourOf(station) is not { } neighbour || section.PlaceNextTo(station) is not { } next) continue;
            _directionByNeighbourId.TryAdd(neighbour.Id, next);
            var fromStation = section.Places[0].Id == station.Id;
            var stretches = fromStation ? section.TrackStretches : [.. section.TrackStretches.Reverse()];
            if (stretches[0].SideAt(station) is var side and not ExitSide.Unknown) _sideByDirectionId.TryAdd(next.Id, side);
            Learn(next, DistanceOf(stretches.Take(1)));
            var farEnd = fromStation ? section.Places[^1] : section.Places[0];
            if (farEnd.Id == neighbour.Id) Learn(neighbour, DistanceOf(stretches));
        }
    }

    /// <summary>
    /// The direction the section runs in at the station, or null when the station's dispatcher has no part at
    /// either end of it.
    /// </summary>
    public OperationPlace? DirectionOf(TrainSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (section.PlaceNextTo(_station) is { } next) return next;
        return section.NeighbourOf(_station) is { } neighbour
            ? _directionByNeighbourId.GetValueOrDefault(neighbour.Id, neighbour)
            : null;
    }

    /// <summary>
    /// The side of the station the line to a direction or neighbour leaves from, as the track stretches state it;
    /// <see cref="ExitSide.Unknown"/> when they do not.
    /// </summary>
    public ExitSide SideOf(OperationPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        var direction = _directionByNeighbourId.GetValueOrDefault(place.Id, place);
        return _sideByDirectionId.GetValueOrDefault(direction.Id, ExitSide.Unknown);
    }

    /// <summary>
    /// Directions or neighbours laid out as a viewer sees them, from left to right with the station in the middle: the
    /// lines on the left, farthest first; then those leaving up and down; then those on the right, nearest first; and
    /// last those whose side is not known, by name. Places on a known side are ordered by their distance from the
    /// station along the line, and else by name.
    /// </summary>
    /// <param name="places">The directions or neighbours to lay out.</param>
    public IReadOnlyList<StationSide> SidesOf(IEnumerable<OperationPlace> places)
    {
        ArgumentNullException.ThrowIfNull(places);
        return [.. places
            .DistinctBy(p => p.Id)
            .GroupBy(SideOf)
            .OrderBy(side => side.Key switch
            {
                ExitSide.Left => 0,
                ExitSide.Up => 1,
                ExitSide.Down => 2,
                ExitSide.Right => 3,
                _ => 4,
            })
            .Select(side => new StationSide(side.Key, side.Key switch
            {
                ExitSide.Left => [.. side.OrderByDescending(DistanceTo).ThenByDescending(p => p.Name, StringComparer.CurrentCulture)],
                ExitSide.Unknown => [.. side.OrderBy(p => p.Name, StringComparer.CurrentCulture)],
                _ => [.. side.OrderBy(DistanceTo).ThenBy(p => p.Name, StringComparer.CurrentCulture)],
            }))];
    }

    private double DistanceTo(OperationPlace place) => _distanceByPlaceId.GetValueOrDefault(place.Id, double.MaxValue);

    private void Learn(OperationPlace place, double distance)
    {
        if (!_distanceByPlaceId.TryGetValue(place.Id, out var known) || distance < known) _distanceByPlaceId[place.Id] = distance;
    }

    // Along the line: the stretches' lengths when all are known, otherwise how many stretches there are.
    private static double DistanceOf(IEnumerable<TrackStretch> stretches)
    {
        var list = stretches.ToList();
        return list.All(s => s.Length is > 0) ? list.Sum(s => s.Length!.Value) : list.Count;
    }
}
