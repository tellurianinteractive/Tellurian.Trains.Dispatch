using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

// The tracks of a place as they are joined, laid out in rows with 45° between them, and with the left end of the place
// to the left in the diagram. Sidings that no train is planned on are left out. Coordinates are from the middle of the box.
internal sealed class EbicosTrackPlan
{
    private const double RowHeight = EbicosPlace.TrackSpacing;
    private const double SameRow = 20; // Millimetres between tracks that are drawn in the same row.
    private const double ShortestTrack = 14;
    private const double RoomForNumber = 96; // For the designation of a station track and the number of its train.
    private const double RoomForExits = 40; // At each end, where tracks are led to the lines.

    private readonly TrackPlan _plan;
    private readonly bool _isTurned;
    private readonly List<TrackPlanSegment> _segments;
    private readonly Dictionary<int, TrackPlanNode> _nodes;
    private readonly List<double> _rows;
    private readonly Dictionary<int, double> _x = [];

    private EbicosTrackPlan(TrackPlan plan, HashSet<int> stationTrackIds, bool isTurned)
    {
        _plan = plan;
        _isTurned = isTurned;
        _nodes = plan.Nodes.ToDictionary(node => node.Id);
        _segments = Shown(plan, stationTrackIds);
        _rows = Rows();
        JoinLevelPieces();
        PlaceNodes(stationTrackIds);
        HalfWidth = _x.Values.DefaultIfEmpty(0).Max() / 2 + RoomForExits;
    }

    public double HalfWidth { get; }

    public double HalfHeight => (_rows.Count - 1) * RowHeight / 2;

    // The plan of a place, when all its tracks are linked to the drawing and at least one of them leads to a neighbour.
    // isToTheRight: whether a neighbouring location is to the right of the place.
    public static EbicosTrackPlan? Of(TopologyPlace place, Func<int, bool?> isToTheRight)
    {
        if (place.TrackPlan is not { } plan || place.Tracks.Count == 0 || !place.Tracks.All(track => plan.HasTrack(track.StationTrackId))) return null;
        var nodes = plan.Nodes.ToDictionary(node => node.Id);
        var middle = (nodes.Values.Min(node => node.X) + nodes.Values.Max(node => node.X)) / 2;
        var votes = plan.Exits
            .Where(exit => exit.NeighbourId is not null)
            .Select(exit => isToTheRight(exit.NeighbourId!.Value) is { } isRight ? isRight == nodes[exit.NodeId].X > middle ? 1 : -1 : 0)
            .ToList();
        return votes.Count == 0 ? null : new(plan, [.. place.Tracks.Select(track => track.StationTrackId)], votes.Sum() < 0);
    }

    // Whether the line to a neighbour leaves from the right end; null when the plan doesn't lead there.
    public bool? LeavesToTheRight(int neighbourId) =>
        ExitsTo(neighbourId) is [var exit, ..] ? _x[exit.NodeId] > _x.Values.Max() / 2 : null;

    // The middle of the rows that the tracks towards a neighbour leave from.
    public double ExitY(int neighbourId) => ExitsTo(neighbourId).Average(exit => YOf(_nodes[exit.NodeId]));

    // The points where the tracks towards a neighbour leave, from left to right looking out.
    public IReadOnlyList<Point> ExitsOf(int neighbourId) => [.. ExitsTo(neighbourId).Select(exit => PointOf(_nodes[exit.NodeId]))];

    public IEnumerable<(TrackPlanSegment Segment, IReadOnlyList<Point> Points)> Tracks =>
        _segments.Select(segment => (segment, (IReadOnlyList<Point>)PointsOf(segment)));

    // The level part of the longest piece of a station track, for its designation and the number of its train.
    public (Point Left, Point Right) LevelPartOf(int stationTrackId)
    {
        var points = PointsOf(_segments.Where(segment => segment.StationTrackId == stationTrackId).MaxBy(segment => segment.Length)!);
        return points.Zip(points.Skip(1)).MaxBy(piece => Math.Abs(piece.Second.X - piece.First.X) - Math.Abs(piece.Second.Y - piece.First.Y));
    }

    private List<TrackPlanExit> ExitsTo(int neighbourId) =>
        [.. _plan.Exits.Where(exit => exit.NeighbourId == neighbourId && _x.ContainsKey(exit.NodeId)).OrderBy(exit => exit.TrackFromLeft)];

    // Without the track that ends somewhere trains aren't planned to go, again and again until nothing more does.
    private static List<TrackPlanSegment> Shown(TrackPlan plan, HashSet<int> stationTrackIds)
    {
        var exits = plan.Exits.Where(exit => exit.NeighbourId is not null).Select(exit => exit.NodeId).ToHashSet();
        var segments = plan.Segments.Select(segment => segment.StationTrackId is int id && !stationTrackIds.Contains(id) ? segment with { StationTrackId = null } : segment).ToList();
        while (segments.RemoveAll(segment => segment.StationTrackId is null && (IsEnd(segment.StartId) || IsEnd(segment.EndId))) > 0) { }
        return segments;

        bool IsEnd(int nodeId) => !exits.Contains(nodeId) && segments.Count(segment => segment.StartId == nodeId || segment.EndId == nodeId) == 1;
    }

    // Pieces in the same row that only continue each other, now that what joined them is left out, become one.
    private void JoinLevelPieces()
    {
        var exits = _plan.Exits.Select(exit => exit.NodeId).ToHashSet();
        foreach (var node in _nodes.Values.Where(node => !exits.Contains(node.Id)))
        {
            if (_segments.Where(segment => segment.StartId == node.Id || segment.EndId == node.Id).ToList() is not [var first, var second]) continue;
            var row = RowOf(node.Y);
            if (first.StationTrackId != second.StationTrackId || !IsLevel(first) || !IsLevel(second) || RowOf(first.Y) != row || RowOf(second.Y) != row) continue;
            var (start, end) = (first.StartId == node.Id ? first.EndId : first.StartId, second.StartId == node.Id ? second.EndId : second.StartId);
            if (start == end) continue;
            _segments[_segments.IndexOf(first)] = first with { StartId = start, EndId = end, Length = first.Length + second.Length };
            _segments.Remove(second);
        }
    }

    // Level track, as opposed to track that leads across: it runs where one of its ends is, or beyond both.
    private bool IsLevel(TrackPlanSegment segment)
    {
        var (start, end) = (_nodes[segment.StartId].Y, _nodes[segment.EndId].Y);
        return Math.Abs(segment.Y - start) < SameRow || Math.Abs(segment.Y - end) < SameRow || segment.Y > Math.Max(start, end) || segment.Y < Math.Min(start, end);
    }

    // The distances across the place that have a row, from the top.
    private List<double> Rows()
    {
        var rows = new List<double>();
        var levels = _segments.Where(IsLevel).Select(segment => segment.Y)
            .Concat(_plan.Exits.Where(exit => exit.NeighbourId is not null).Select(exit => _nodes[exit.NodeId].Y));
        foreach (var y in levels.OrderDescending())
            if (rows.Count == 0 || rows[^1] - y >= SameRow) rows.Add(y);
        if (_isTurned) rows.Reverse();
        return rows;
    }

    private int RowOf(double y) => _rows.Index().MinBy(row => Math.Abs(row.Item - y)).Index;

    // A track that ends is level to its end, though it may be curved there.
    private int RowOf(TrackPlanNode node) =>
        _segments.Where(segment => segment.StartId == node.Id || segment.EndId == node.Id).Take(2).ToList() is [var only] && IsLevel(only) && !_plan.Exits.Any(exit => exit.NodeId == node.Id)
            ? RowOf(only.Y)
            : RowOf(node.Y);

    private double Across(TrackPlanNode node) => _isTurned ? -node.X : node.X;

    // Each point as far to the left as the track before it needs, and a track that begins inside the place as far to the right as
    // the track after it allows. The points where lines leave are at the ends.
    private void PlaceNodes(HashSet<int> stationTrackIds)
    {
        var longest = _segments.Where(segment => segment.StationTrackId is int id && stationTrackIds.Contains(id))
            .GroupBy(segment => segment.StationTrackId)
            .Select(track => track.MaxBy(segment => segment.Length)!.Id)
            .ToHashSet();
        var order = _segments.SelectMany(segment => new[] { segment.StartId, segment.EndId }).Distinct().OrderBy(id => Across(_nodes[id])).ThenBy(id => id).ToList();
        var rank = order.Index().ToDictionary(node => node.Item, node => node.Index);
        var links = _segments.Select(segment => (
                From: rank[segment.StartId] < rank[segment.EndId] ? segment.StartId : segment.EndId,
                To: rank[segment.StartId] < rank[segment.EndId] ? segment.EndId : segment.StartId,
                Room: RoomFor(segment, longest.Contains(segment.Id))))
            .Concat(BesideEachOther(rank))
            .ToList();
        foreach (var id in order) _x[id] = links.Where(link => link.To == id).Select(link => _x[link.From] + link.Room).DefaultIfEmpty(0).Max();

        var width = _x.Values.DefaultIfEmpty(0).Max();
        var middle = order.Count == 0 ? 0 : (Across(_nodes[order[0]]) + Across(_nodes[order[^1]])) / 2;
        foreach (var exit in _plan.Exits.Where(exit => exit.NeighbourId is not null && _x.ContainsKey(exit.NodeId) && Across(_nodes[exit.NodeId]) > middle))
            _x[exit.NodeId] = width;
        foreach (var id in Enumerable.Reverse(order).Where(id => links.TrueForAll(link => link.To != id) && !_plan.Exits.Any(exit => exit.NeighbourId is not null && exit.NodeId == id)))
            _x[id] = links.Where(link => link.From == id).Select(link => _x[link.To] - link.Room).DefaultIfEmpty(0).Min();
    }

    // Tracks after each other in the same row, that don't meet.
    private IEnumerable<(int From, int To, double Room)> BesideEachOther(Dictionary<int, int> rank)
    {
        var level = _segments.Where(IsLevel)
            .Select(segment => (Row: RowOf(segment.Y), Left: rank[segment.StartId] < rank[segment.EndId] ? segment.StartId : segment.EndId, Right: rank[segment.StartId] < rank[segment.EndId] ? segment.EndId : segment.StartId))
            .ToList();
        return
            from first in level
            from second in level
            where first.Row == second.Row && first.Right != second.Left && rank[first.Right] < rank[second.Left]
            select (first.Right, second.Left, ShortestTrack);
    }

    private double RoomFor(TrackPlanSegment segment, bool hasNumber)
    {
        var (start, end) = (RowOf(_nodes[segment.StartId]), RowOf(_nodes[segment.EndId]));
        if (!IsLevel(segment)) return Math.Max(ShortestTrack, Math.Abs(start - end) * RowHeight);
        var row = RowOf(segment.Y);
        return (Math.Abs(start - row) + Math.Abs(row - end)) * RowHeight + (hasNumber ? RoomForNumber : ShortestTrack);
    }

    private double YOfRow(int row) => row * RowHeight - HalfHeight;

    private double YOf(TrackPlanNode node) => YOfRow(RowOf(node));

    private Point PointOf(TrackPlanNode node) => new(_x[node.Id] + RoomForExits - HalfWidth, YOf(node));

    private List<Point> PointsOf(TrackPlanSegment segment)
    {
        var (start, end) = (PointOf(_nodes[segment.StartId]), PointOf(_nodes[segment.EndId]));
        if (!IsLevel(segment)) return [start, end];
        var y = YOfRow(RowOf(segment.Y));
        var direction = Math.Sign(end.X - start.X);
        var points = new List<Point> { start };
        if (start.Y != y) points.Add(new(start.X + direction * Math.Abs(y - start.Y), y));
        if (end.Y != y) points.Add(new(end.X - direction * Math.Abs(y - end.Y), y));
        points.Add(end);
        return points;
    }
}
