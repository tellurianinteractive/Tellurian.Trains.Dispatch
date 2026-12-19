namespace Tellurian.Trains.Dispatch.Diagrams;

// The way a track is drawn: straight pieces, each beginning where the one before it ended.
internal sealed record TrackPath(IReadOnlyList<Point> Points)
{
    // How much of the path is in line with its ends before it turns.
    private const double Stub = 8;

    public IEnumerable<(Point From, Point To)> Pieces => Points.Zip(Points.Skip(1));

    public (Point From, Point To) LongestPiece => Pieces.MaxBy(piece => (piece.To - piece.From).Length);

    // A path that is level at both ends, or upright, with one piece at 45° between them: nearest to the start or to the
    // end. Where there is no room for 45°, the piece is steeper.
    public static TrackPath Between(Point start, Point end, bool isUpright, bool turnsNearStart)
    {
        var delta = end - start;
        var (along, across) = isUpright ? (delta.Y, delta.X) : (delta.X, delta.Y);
        if (Math.Abs(across) < 0.5) return new([start, end]);
        var room = Math.Max(0, Math.Abs(along) - 2 * Stub);
        var turn = Math.Min(Math.Abs(across), room);
        var direction = isUpright ? new Point(0, Math.Sign(along)) : new Point(Math.Sign(along), 0);
        var straight = turnsNearStart ? (Math.Abs(along) - room) / 2 : (Math.Abs(along) + room) / 2 - turn;
        return new([start, start + direction * straight, end - direction * (Math.Abs(along) - straight - turn), end]);
    }

    // The path moved to the left, looking along it, with the same distance everywhere.
    public TrackPath MovedLeft(double distance)
    {
        if (distance == 0) return this;
        var normals = Pieces.Select(piece => (piece.To - piece.From).Unit.Left).ToList();
        return new([.. Points.Select((point, i) =>
        {
            var before = normals[Math.Max(i - 1, 0)];
            var after = normals[Math.Min(i, normals.Count - 1)];
            return point + (before + after) * (distance / (1 + before.Dot(after)));
        })]);
    }
}
