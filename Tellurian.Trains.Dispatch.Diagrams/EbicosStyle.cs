using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

internal sealed class EbicosStyle : IDiagramStyle
{
    // As in the Yard Controller, where the numbers of trains are equally wide.
    private const string NumberFont = "ui-monospace, 'Cascadia Mono', Consolas, 'DejaVu Sans Mono', 'Liberation Mono', monospace";
    private const string AsText = "\uFE0E"; // After an arrow: show it as text in the colour given, not as an emoji.
    private const string TextFont = "sans-serif";
    private const int Bold = 700;
    private const double NumberSize = 11;
    private const double NumberHeight = 8; // Of digits, which have nothing below the baseline.
    private const double NumberGap = 5;
    private const double TrackWidth = 4;
    private const double FrameWidth = 1;
    private const double Margin = 16;

    public string Name => "EBICOS 900";

    public Diagram Draw(LayoutTopology topology, DiagramContent content)
    {
        var layout = new EbicosLayout(topology);
        // Where lines cross, the one with a train is seen.
        var lines = topology.Lines
            .SelectMany(line => line.Tracks.Select(track => (Track: track, Path: layout.PathOf(line, track))))
            .OrderBy(line => content.StateOf(line.Track));
        return Diagram.Around(
            [
                .. lines.SelectMany(line => line.Path.Pieces.Select(piece => TrackOf(piece.From, piece.To, content.StateOf(line.Track)))),
                .. layout.Places.SelectMany(place => ShapesOf(place, layout.HasUprightLine(place), content)),
                .. NumbersOf(topology, layout, content),
            ],
            EbicosColors.Background, Margin);
    }

    private static DiagramLine TrackOf(Point from, Point to, SectionState state) =>
        new(from.X, from.Y, to.X, to.Y, state.Color, TrackWidth) { HasRoundEnds = true };

    private static IEnumerable<DiagramShape> ShapesOf(EbicosPlace place, bool hasUprightLine, DiagramContent content)
    {
        var (left, top) = (place.X - place.HalfWidth, place.Y - place.HalfHeight);
        if (place.IsBox)
            yield return new DiagramRectangle(new(left, top, 2 * place.HalfWidth, 2 * place.HalfHeight), EbicosColors.Background, EbicosColors.Frame, FrameWidth);

        for (var i = 0; i < place.Place.Tracks.Count; i++)
        {
            var track = place.Place.Tracks[i];
            var y = place.TrackY(i);
            yield return TrackOf(new(place.TrackLeft, y), new(place.TrackRight, y), content.StateOf(track));
            var designation = new DiagramText(place.DesignationX, y + NumberHeight / 2, track.Designation, DiagramTextAnchor.Start, NumberSize, EbicosColors.Text)
            {
                FontFamily = TextFont,
                FontWeight = Bold,
            };
            // The track is broken behind its designation.
            var gap = designation.Bounds.Expanded(2, 0);
            yield return new DiagramRectangle(gap, EbicosColors.Background, "none", 0);
            yield return designation;
        }

        // Beside a line that meets the place from above.
        var (nameX, anchor) = place.IsBox ? (left, DiagramTextAnchor.Start)
            : hasUprightLine ? (place.X + place.HalfWidth + EbicosPlace.NameGap, DiagramTextAnchor.Start)
            : (place.X, DiagramTextAnchor.Middle);
        yield return new DiagramText(nameX, top - EbicosPlace.NameGap, place.Place.Signature, anchor, EbicosPlace.NameSize, EbicosColors.Text)
        {
            FontFamily = TextFont,
            FontWeight = Bold,
        };
    }

    // Trains on the same section, on the same side of its track, are written after each other.
    private static IEnumerable<DiagramShape> NumbersOf(LayoutTopology topology, EbicosLayout layout, DiagramContent content) =>
        content.Trains
            .Select(train => (Train: train, Position: PositionOf(train, topology, layout)))
            .Where(train => train.Position is not null)
            .GroupBy(train => (train.Train.Section, train.Position!.Value.At, train.Position.Value.Angle))
            .Select(trains => NumberAt(
                trains.Key.At,
                trains.Key.Angle,
                string.Join("  ", trains.Select(train => TextOf(train.Train, train.Position!.Value.Direction))),
                content.StateOf(trains.Key.Section).Color));

    // The number and the delay, with an arrow at the end that goes first.
    private static string TextOf(DiagramTrain train, TrainDirection direction)
    {
        var text = train.DelayMinutes switch
        {
            > 0 => $"{train.Number} +{train.DelayMinutes}",
            < 0 => $"{train.Number} −{-train.DelayMinutes}",
            _ => train.Number,
        };
        return direction switch
        {
            TrainDirection.Forward => $"{text}▶{AsText}",
            TrainDirection.Backward => $"◀{AsText}{text}",
            TrainDirection.Up => $"{text}▲{AsText}",
            TrainDirection.Down => $"{text}▼{AsText}",
            _ => text,
        };
    }

    private static DiagramText NumberAt(Point at, double angle, string text, string color) =>
        new(at.X, at.Y, text, DiagramTextAnchor.Middle, NumberSize, color)
        {
            Angle = angle,
            FontFamily = NumberFont,
            FontWeight = Bold,
        };

    // Null for a train on a section that isn't in the diagram.
    private static TrainNumberPosition? PositionOf(DiagramTrain train, LayoutTopology topology, EbicosLayout layout) => train.Section switch
    {
        StationTrackSection track => PositionAt(track, train.TowardsLocationId, topology, layout),
        LineTrackSection track => PositionOn(track, train.TowardsLocationId, topology, layout),
    };

    private static TrainNumberPosition? PositionAt(StationTrackSection track, int? towards, LayoutTopology topology, EbicosLayout layout)
    {
        if (topology.PlaceOf(track.LocationId) is not { } found) return null;
        var place = layout.PlaceOf(found.LocationId);
        var index = found.Tracks.Index().Where(t => t.Item.StationTrackId == track.StationTrackId).Select(t => (int?)t.Index).FirstOrDefault();
        if (index is not { } row) return null;
        var direction = DirectionFrom(place, towards, topology, layout);
        var middle = new Point(place.NumberX, place.TrackY(row));
        return Beside(middle, middle + new Point(1, 0), isAbove: direction is not TrainDirection.Backward, direction);
    }

    // Out of the side of the box that the line to the next place leaves from; unknown when that place isn't shown.
    private static TrainDirection DirectionFrom(EbicosPlace place, int? towards, LayoutTopology topology, EbicosLayout layout)
    {
        if (towards is not { } id || topology.PlaceOf(id) is null) return TrainDirection.Unknown;
        var next = layout.PlaceOf(id);
        var isUpright = topology.LineBetween(place.Place.LocationId, id) is { } line ? layout.IsUpright(line) : next.X == place.X;
        return isUpright
            ? next.Y < place.Y ? TrainDirection.Up : TrainDirection.Down
            : next.X < place.X ? TrainDirection.Backward : TrainDirection.Forward;
    }

    private static TrainNumberPosition? PositionOn(LineTrackSection track, int? towards, LayoutTopology topology, EbicosLayout layout)
    {
        if (topology.LineBetween(track.FromLocationId, track.ToLocationId) is not { } line || !line.Tracks.Contains(track)) return null;
        var (from, to) = layout.PathOf(line, track).LongestPiece;
        var (start, end) = IsReadBackwards(from, to) ? (to, from) : (from, to);
        var above = (end - start).Unit.Left;
        var left = (to - from).Unit.Left;
        // Outside the track on double track; on a single one above it when the train goes the way the text is read.
        var offset = EbicosLayout.LeftOffsetOf(line, track);
        var side = offset != 0 ? left * offset : towards == line.FromLocationId ? left * -1 : left;
        var isForward = (towards == line.ToLocationId) == (start == from);
        var direction = towards is null ? TrainDirection.Unknown : isForward ? TrainDirection.Forward : TrainDirection.Backward;
        return Beside(start, end, side.Dot(above) > 0, direction);
    }

    // Text is never upside down, and reads downwards when it is upright.
    private static bool IsReadBackwards(Point from, Point to) =>
        Math.Abs(to.X - from.X) < 0.001 ? to.Y < from.Y : to.X < from.X;

    private static TrainNumberPosition Beside(Point start, Point end, bool isAbove, TrainDirection trainDirection)
    {
        var direction = (end - start).Unit;
        var middle = (start + end) * 0.5;
        var baseline = middle + direction.Left * (isAbove ? NumberGap : -(NumberGap + NumberHeight));
        return new(baseline, Math.Atan2(direction.Y, direction.X) * 180 / Math.PI, trainDirection);
    }
}
