using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

// Where everything is. Places keep their order from left to right and their rows, as arranged in the plan, but are moved
// apart to give room for boxes and for a train number on every line.
internal sealed class EbicosLayout
{
    private const double LineRoom = 76;
    private const double PlaceGap = 16;
    private const double RowGap = 56;
    private const double LineSpacing = 32; // Between lines that meet the same side of a box.
    private const double LevelRoom = 72; // The least distance between two boxes for a line from side to side.
    private const double UprightInset = 16; // From the end of a box to an upright line that leaves from there.
    private const double TrackGap = 18; // Wide enough to be seen as two tracks when the whole layout is fitted to a screen.

    private readonly Dictionary<int, EbicosPlace> _places;
    private readonly Dictionary<(TopologyLine Line, int LocationId), double> _offsets = [];
    private readonly LayoutTopology _topology;
    private readonly LayoutTopology? _whole;

    public EbicosLayout(LayoutTopology topology, LayoutTopology? whole)
    {
        _topology = topology;
        _whole = whole;
        _places = topology.Places.ToDictionary(place => place.LocationId, place => new EbicosPlace(place));
        foreach (var place in _places.Values) place.Plan = PlanOf(place.Place);
        PlaceColumns();
        PlaceLinesAlongBoxes();
        PlaceRows();
    }

    public IReadOnlyCollection<EbicosPlace> Places => _places.Values;

    public EbicosPlace PlaceOf(int locationId) => _places[locationId];

    // A place of the whole topology, also when it isn't drawn.
    public TopologyPlace? PlaceBeyond(int locationId) => _whole?.PlaceOf(locationId);

    public bool HasUprightLine(EbicosPlace place) => LinesOf(place).Any(IsUpright);

    // How far from the left end of a box its name begins, beside a line that meets the box from above there.
    public double NameInsetOf(EbicosPlace place) =>
        place.Plan is not null && LinesOf(place).Any(line => IsUpright(line) && OtherEnd(line, place).Y < place.Y && _offsets[(line, place.Place.LocationId)] < 0)
            ? UprightInset + TrackGap + EbicosPlace.NameGap
            : 0;

    // How far a track of a line is to the left of its middle, looking from the line's first place.
    public static double LeftOffsetOf(TopologyLine line, LineTrackSection track) =>
        ((line.Tracks.Count + 1) / 2.0 - track.TrackNumber) * TrackGap;

    public TrackPath PathOf(TopologyLine line, LineTrackSection track)
    {
        var from = _places[line.FromLocationId];
        var to = _places[line.ToLocationId];
        var isUpright = IsUpright(line);
        // A branch turns off where it leaves the junction, so that it isn't taken for a track of the line it leaves.
        var turnsNearStart = LinesOf(from).Count() >= LinesOf(to).Count();
        return TrackPath.Between(EndAt(from, to, line, isUpright), EndAt(to, from, line, isUpright), isUpright, turnsNearStart)
            .MovedLeft(LeftOffsetOf(line, track));
    }

    private IEnumerable<TopologyLine> LinesOf(EbicosPlace place) =>
        _topology.Lines.Where(line => line.FromLocationId == place.Place.LocationId || line.ToLocationId == place.Place.LocationId);

    private EbicosPlace OtherEnd(TopologyLine line, EbicosPlace place) =>
        _places[line.FromLocationId == place.Place.LocationId ? line.ToLocationId : line.FromLocationId];

    // From the top of one box to the bottom of another, as they are too close sideways, or as the track leaves one of them
    // from the end that is away from the other.
    public bool IsUpright(TopologyLine line)
    {
        var from = _places[line.FromLocationId];
        var to = _places[line.ToLocationId];
        return RowOf(from) != RowOf(to) && (Math.Abs(from.X - to.X) < from.HalfWidth + to.HalfWidth + LevelRoom || LeavesAwayFrom(from, to) || LeavesAwayFrom(to, from));
    }

    private static bool LeavesAwayFrom(EbicosPlace place, EbicosPlace other) =>
        place.Plan?.LeavesToTheRight(other.Place.LocationId) is { } isRight && isRight != other.X > place.X;

    // The track inside a place that leads the tracks of its drawing to those of its lines, as the box has them on its edge.
    public IEnumerable<(LineTrackSection Track, Point From, Point To, bool IsUpright)> LeadsOf(EbicosPlace place)
    {
        if (place.Plan is not { } plan) yield break;
        var middle = new Point(place.X, place.Y);
        foreach (var line in LinesOf(place))
        {
            var isFirst = line.FromLocationId == place.Place.LocationId;
            var exits = plan.ExitsOf(isFirst ? line.ToLocationId : line.FromLocationId);
            if (exits.Count == 0) continue;
            // From left to right looking out, as the exits are.
            var tracks = isFirst ? line.Tracks : [.. line.Tracks.Reverse()];
            for (var i = 0; i < Math.Max(exits.Count, tracks.Count); i++)
            {
                var track = tracks[Math.Min(i, tracks.Count - 1)];
                var points = PathOf(line, track).Points;
                yield return (track, middle + exits[Math.Min(i, exits.Count - 1)], isFirst ? points[0] : points[^1], IsUpright(line));
            }
        }
    }

    // A place in the same row as a neighbour that its track leaves away from can't be drawn as it is joined.
    private EbicosTrackPlan? PlanOf(TopologyPlace place)
    {
        var plan = EbicosTrackPlan.Of(place, id => _topology.PlaceOf(id) is { } other && other.X != place.X ? other.X > place.X : null);
        var isPossible = _topology.Lines
            .Where(line => line.FromLocationId == place.LocationId || line.ToLocationId == place.LocationId)
            .Select(line => _topology.PlaceOf(line.FromLocationId == place.LocationId ? line.ToLocationId : line.FromLocationId)!)
            .All(other => Math.Round(other.Y) != Math.Round(place.Y) || plan?.LeavesToTheRight(other.LocationId) is not { } isRight || isRight == other.X > place.X);
        return isPossible ? plan : null;
    }

    private static double RowOf(EbicosPlace place) => Math.Round(place.Place.Y);

    private void PlaceColumns()
    {
        var done = new List<EbicosPlace>();
        var (x, before) = (0.0, (double?)null);
        foreach (var column in _places.Values.GroupBy(place => place.Place.X).OrderBy(column => column.Key))
        {
            x += column.Key - (before ?? column.Key);
            foreach (var place in column)
            {
                foreach (var other in done.Where(other => RowOf(other) == RowOf(place)))
                {
                    var room = _topology.LineBetween(place.Place.LocationId, other.Place.LocationId) is null ? PlaceGap : LineRoom;
                    x = Math.Max(x, other.X + other.Reach + room + place.Reach);
                }
            }
            foreach (var place in column) place.X = x;
            done.AddRange(column);
            before = column.Key;
        }
    }

    // Lines that meet the same side of a box are spread along it in the order of where they go. One that goes straight on
    // has the middle.
    private void PlaceLinesAlongBoxes()
    {
        foreach (var place in _places.Values)
        {
            var sides = LinesOf(place)
                .Select(line => (Line: line, Other: OtherEnd(line, place), IsUpright: IsUpright(line)))
                .GroupBy(end => (end.IsUpright, IsAfter: end.IsUpright ? end.Other.Place.Y > place.Place.Y : end.Other.X > place.X));
            foreach (var side in sides)
            {
                var ends = side.OrderBy(end => side.Key.IsUpright ? end.Other.X : end.Other.Place.Y).ToList();
                var straight = ends.FindIndex(end => side.Key.IsUpright ? end.Other.X == place.X : RowOf(end.Other) == RowOf(place));
                var middle = straight >= 0 ? straight : (ends.Count - 1) / 2.0;
                for (var i = 0; i < ends.Count; i++)
                {
                    var offset = OffsetAt(place, ends[i].Other, side.Key.IsUpright) ?? (place.IsBox ? (i - middle) * LineSpacing : 0);
                    if (i > 0 && place.Plan is not null) offset = Math.Max(offset, _offsets[(ends[i - 1].Line, place.Place.LocationId)] + LineSpacing);
                    _offsets[(ends[i].Line, place.Place.LocationId)] = offset;
                    if (!side.Key.IsUpright) place.MakeRoomFor(offset);
                }
            }
        }
    }

    // Where the drawing has the track to a neighbour: in its rows, or, for an upright line, at the end it leaves from.
    private static double? OffsetAt(EbicosPlace place, EbicosPlace other, bool isUpright)
    {
        var id = other.Place.LocationId;
        if (place.Plan is not { } plan || plan.LeavesToTheRight(id) is not { } isRight) return null;
        return isUpright ? (isRight ? 1 : -1) * (place.HalfWidth - UprightInset) : plan.ExitY(id);
    }

    private void PlaceRows()
    {
        var (y, before, below) = (0.0, (double?)null, 0.0);
        foreach (var row in _places.Values.GroupBy(RowOf).OrderBy(row => row.Key))
        {
            if (before is { } rowBefore) y += Math.Max(row.Key - rowBefore, below + RowGap + row.Max(place => place.ReachAbove));
            foreach (var place in row) place.Y = y;
            before = row.Key;
            below = row.Max(place => place.HalfHeight);
        }
    }

    private Point EndAt(EbicosPlace place, EbicosPlace other, TopologyLine line, bool isUpright)
    {
        var offset = _offsets[(line, place.Place.LocationId)];
        return isUpright
            ? new(place.X + offset, place.Y + Math.Sign(other.Y - place.Y) * place.HalfHeight)
            : new(place.X + Math.Sign(other.X - place.X) * place.HalfWidth, place.Y + offset);
    }
}
