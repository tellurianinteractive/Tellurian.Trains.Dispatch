using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

// whole: the topology that a part of is drawn, or null when all of it is.
internal sealed class EbicosStyle(LayoutTopology? whole = null) : IDiagramStyle
{
    // As in the Yard Controller, where the numbers of trains are equally wide.
    private const string NumberFont = "ui-monospace, 'Cascadia Mono', Consolas, 'DejaVu Sans Mono', 'Liberation Mono', monospace";
    private const string AsText = "\uFE0E"; // After an arrow: show it as text in the colour given, not as an emoji.
    private const string TextFont = "sans-serif";
    private const int Bold = 700;
    private const double NumberSize = 11;
    private const double NumberHeight = 8; // Of digits, which have nothing below the baseline.
    private const double NumberGap = 5;
    private const double CharacterWidth = NumberSize * 0.58; // Reckoned, of the fonts above.
    private const double TrainGap = 2 * CharacterWidth;
    private const double TrackWidth = 4;
    private const double FrameWidth = 1;
    private const double Margin = 16;

    public string Name => "EBICOS 900";

    public Diagram Draw(LayoutTopology topology, DiagramContent content)
    {
        var layout = new EbicosLayout(topology, whole);
        // Where lines cross, the one with a train is seen.
        var lines = topology.Lines
            .SelectMany(line => line.Tracks.Select(track => (Track: track, Path: layout.PathOf(line, track))))
            .OrderBy(line => content.StateOf(line.Track));
        return Diagram.Around(
            [
                .. lines.SelectMany(line => line.Path.Pieces.Select(piece => TrackOf(piece.From, piece.To, content.StateOf(line.Track)))),
                .. layout.Places.SelectMany(place => ShapesOf(place, layout, content)),
                .. NumbersOf(topology, layout, content).SelectMany(number => number.Texts),
            ],
            EbicosColors.Background, Margin);
    }

    public IReadOnlyList<TrainArea> TrainAreasOf(LayoutTopology topology, DiagramContent content) =>
        [.. NumbersOf(topology, new EbicosLayout(topology, whole), content).Select(number => new TrainArea(number.Trains, number.Texts.Select(text => text.Bounds).Aggregate((all, next) => all.Including(next))))];

    private static DiagramLine TrackOf(Point from, Point to, SectionState state) =>
        new(from.X, from.Y, to.X, to.Y, state.Color, TrackWidth) { HasRoundEnds = true };

    private static IEnumerable<DiagramShape> ShapesOf(EbicosPlace place, EbicosLayout layout, DiagramContent content)
    {
        var (left, top) = (place.X - place.HalfWidth, place.Y - place.HalfHeight);
        if (place.IsBox)
            yield return new DiagramRectangle(new(left, top, 2 * place.HalfWidth, 2 * place.HalfHeight), EbicosColors.Background, EbicosColors.Frame, FrameWidth);

        foreach (var track in JoinedTracksOf(place, layout, content)) yield return track;
        for (var i = 0; i < place.Place.Tracks.Count; i++)
        {
            var track = place.Place.Tracks[i];
            if (place.Plan is null && place.TrackAt(i) is var (from, to)) yield return TrackOf(from, to, content.StateOf(track));
            var at = place.DesignationAt(i);
            var designation = new DiagramText(at.X, at.Y + NumberHeight / 2, track.Designation, DiagramTextAnchor.Start, NumberSize, EbicosColors.Text)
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
        var (nameX, anchor) = place.IsBox ? (left + layout.NameInsetOf(place), DiagramTextAnchor.Start)
            : layout.HasUprightLine(place) ? (place.X + place.HalfWidth + EbicosPlace.NameGap, DiagramTextAnchor.Start)
            : (place.X, DiagramTextAnchor.Middle);
        yield return new DiagramText(nameX, top - EbicosPlace.NameGap, place.Place.Signature, anchor, EbicosPlace.NameSize, EbicosColors.Text)
        {
            FontFamily = TextFont,
            FontWeight = Bold,
        };
    }

    // The tracks as the drawing joins them; what a train uses is seen where they cross.
    private static IEnumerable<DiagramLine> JoinedTracksOf(EbicosPlace place, EbicosLayout layout, DiagramContent content)
    {
        if (place.Plan is not { } plan) return [];
        var middle = new Point(place.X, place.Y);
        var tracks = plan.Tracks.Select(track => (State: StateOf(track.Segment), Points: (IReadOnlyList<Point>)[.. track.Points.Select(point => middle + point)]));
        var leads = layout.LeadsOf(place).Select(lead => (State: content.StateOf(lead.Track), Points: LeadBetween(lead.From, lead.To, lead.IsUpright)));
        return tracks.Concat(leads)
            .OrderBy(track => track.State)
            .SelectMany(track => track.Points.Zip(track.Points.Skip(1), (from, to) => TrackOf(from, to, track.State)));

        SectionState StateOf(TrackPlanSegment segment) =>
            place.Place.Tracks.FirstOrDefault(track => track.StationTrackId == segment.StationTrackId) is { } track
                ? content.StateOf(track)
                : content.StateOf(new TrackLeadSection(place.Place.LocationId, segment.Id));
    }

    // Level at both ends, or, to an upright line, level and then along it.
    private static IReadOnlyList<Point> LeadBetween(Point from, Point to, bool isUpright) =>
        isUpright ? [from, new(to.X, from.Y), to] : TrackPath.Between(from, to, isUpright: false, turnsNearStart: true).Points;

    // Trains on the same section, on the same side of its track, are written after each other.
    private static IEnumerable<(IReadOnlyList<DiagramTrain> Trains, List<DiagramText> Texts)> NumbersOf(LayoutTopology topology, EbicosLayout layout, DiagramContent content) =>
        content.Trains
            .Select(train => (Train: train, Position: PositionOf(train, topology, layout)))
            .Where(train => train.Position is not null)
            .GroupBy(train => (train.Train.Section, train.Position!.Value.At, train.Position.Value.Angle))
            .Select(trains => ((IReadOnlyList<DiagramTrain>)[.. trains.Select(train => train.Train)], TextsAt(
                trains.Key.At,
                trains.Key.Angle,
                [.. trains.Select(train => (NumberOf(train.Train, train.Position!.Value), DelayOf(train.Train, content)))],
                content.StateOf(trains.Key.Section).Color)));

    // Each number in the colour of the section, and the delay in its own, all centred at the point. The browser's font may be
    // somewhat wider or narrower than reckoned here: so the two meet at the space between them.
    private static List<DiagramText> TextsAt(Point centre, double angle, IReadOnlyList<(string Number, (string Text, string Color)? Delay)> trains, string color)
    {
        if (trains is [(var only, null)]) return [TextAt(centre, only, DiagramTextAnchor.Middle)];
        var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
        var texts = new List<DiagramText>();
        var along = -(trains.Sum(train => WidthOf(train.Number) + (train.Delay is { } delay ? CharacterWidth + WidthOf(delay.Text) : 0)) + (trains.Count - 1) * TrainGap) / 2;
        foreach (var (number, delay) in trains)
        {
            along += WidthOf(number);
            texts.Add(TextAt(PointAt(along), number, DiagramTextAnchor.End));
            if (delay is { } late)
            {
                along += CharacterWidth;
                texts.Add(TextAt(PointAt(along), late.Text, DiagramTextAnchor.Start) with { Color = late.Color });
                along += WidthOf(late.Text);
            }
            along += TrainGap;
        }
        return texts;

        Point PointAt(double distance) => centre + new Point(cos, sin) * distance;

        DiagramText TextAt(Point at, string text, DiagramTextAnchor anchor) => new(at.X, at.Y, text, anchor, NumberSize, color)
        {
            Angle = angle,
            FontFamily = NumberFont,
            FontWeight = Bold,
        };
    }

    private static double WidthOf(string text) => text.Replace(AsText, string.Empty, StringComparison.Ordinal).Length * CharacterWidth;

    // The number with an arrow beside it: at the side that goes first, or, where the train ends, at the side it came from.
    private static string NumberOf(DiagramTrain train, TrainNumberPosition position) => position.Direction switch
    {
        TrainDirection.Forward when position.IsArriving => $"▶{AsText}{train.Number}",
        TrainDirection.Backward when position.IsArriving => $"{train.Number}◀{AsText}",
        TrainDirection.Up when position.IsArriving => $"▲{AsText}{train.Number}",
        TrainDirection.Down when position.IsArriving => $"▼{AsText}{train.Number}",
        TrainDirection.Forward => $"{train.Number}▶{AsText}",
        TrainDirection.Backward => $"◀{AsText}{train.Number}",
        TrainDirection.Up => $"{train.Number}▲{AsText}",
        TrainDirection.Down => $"{train.Number}▼{AsText}",
        _ => train.Number,
    };

    // How long the train is ahead of schedule (+) or behind it (−), in minutes, or in hours and minutes from an hour, told where the train is.
    private static (string Text, string Color)? DelayOf(DiagramTrain train, DiagramContent content)
    {
        if (train.DelayMinutes == 0 && content.StateOf(train.Section) != SectionState.Occupied) return null;
        var text = train.DelayMinutes switch
        {
            > 0 => $"−{train.DelayMinutes.AsMinutesOrHours}",
            < 0 => $"+{(-train.DelayMinutes).AsMinutesOrHours}",
            _ => "±0",
        };
        return (text, EbicosColors.OfDelay(train.DelayMinutes));
    }

    // Null for a train on a section that isn't in the diagram.
    private static TrainNumberPosition? PositionOf(DiagramTrain train, LayoutTopology topology, EbicosLayout layout) => train.Section switch
    {
        StationTrackSection track => PositionAt(track, train, topology, layout),
        LineTrackSection track => PositionOn(track, train.TowardsLocationId, topology, layout),
        TrackLeadSection => null,
    };

    private static TrainNumberPosition? PositionAt(StationTrackSection track, DiagramTrain train, LayoutTopology topology, EbicosLayout layout)
    {
        if (topology.PlaceOf(track.LocationId) is not { } found) return null;
        var place = layout.PlaceOf(found.LocationId);
        var index = found.Tracks.Index().Where(t => t.Item.StationTrackId == track.StationTrackId).Select(t => (int?)t.Index).FirstOrDefault();
        if (index is not { } row) return null;
        var isArriving = train.TowardsLocationId is null;
        var direction = isArriving
            ? Opposite(DirectionFrom(place, train.ComesFromLocationId, topology, layout))
            : DirectionFrom(place, train.TowardsLocationId, topology, layout);
        var middle = place.NumberAt(row);
        return Beside(middle, middle + new Point(1, 0), isAbove: direction is not TrainDirection.Backward, direction) with { IsArriving = isArriving };
    }

    private static TrainDirection Opposite(TrainDirection direction) => direction switch
    {
        TrainDirection.Forward => TrainDirection.Backward,
        TrainDirection.Backward => TrainDirection.Forward,
        TrainDirection.Up => TrainDirection.Down,
        TrainDirection.Down => TrainDirection.Up,
        _ => TrainDirection.Unknown,
    };

    // Out of the side of the box that the line to the next place leaves from. Where that place is beyond what is drawn, the
    // way it is in the whole topology.
    private static TrainDirection DirectionFrom(EbicosPlace place, int? towards, LayoutTopology topology, EbicosLayout layout)
    {
        if (towards is not { } id) return TrainDirection.Unknown;
        if (topology.PlaceOf(id) is null)
        {
            if (layout.PlaceBeyond(id) is not { } beyond) return TrainDirection.Unknown;
            var (dx, dy) = (beyond.X - place.Place.X, beyond.Y - place.Place.Y);
            return DirectionOf(dx, dy, isUpright: Math.Abs(dx) < Math.Abs(dy));
        }
        var next = layout.PlaceOf(id);
        var isUpright = topology.LineBetween(place.Place.LocationId, id) is { } line ? layout.IsUpright(line) : next.X == place.X;
        return DirectionOf(next.X - place.X, next.Y - place.Y, isUpright);
    }

    private static TrainDirection DirectionOf(double dx, double dy, bool isUpright) =>
        isUpright
            ? dy < 0 ? TrainDirection.Up : TrainDirection.Down
            : dx < 0 ? TrainDirection.Backward : TrainDirection.Forward;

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
