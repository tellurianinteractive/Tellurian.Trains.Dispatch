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
        PlaceColumns();
        PlaceLinesAlongBoxes();
        PlaceRows();
    }

    public IReadOnlyCollection<EbicosPlace> Places => _places.Values;

    public EbicosPlace PlaceOf(int locationId) => _places[locationId];

    // A place of the whole topology, also when it isn't drawn.
    public TopologyPlace? PlaceBeyond(int locationId) => _whole?.PlaceOf(locationId);

    public bool HasUprightLine(EbicosPlace place) => LinesOf(place).Any(IsUpright);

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

    // From the top of one box to the bottom of another, as they are too close sideways.
    public bool IsUpright(TopologyLine line)
    {
        var from = _places[line.FromLocationId];
        var to = _places[line.ToLocationId];
        return RowOf(from) != RowOf(to) && Math.Abs(from.X - to.X) < from.HalfWidth + to.HalfWidth + LevelRoom;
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
                    var offset = place.IsBox ? (i - middle) * LineSpacing : 0;
                    _offsets[(ends[i].Line, place.Place.LocationId)] = offset;
                    if (!side.Key.IsUpright) place.MakeRoomFor(offset);
                }
            }
        }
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
