using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Draws the shown part of the layout with its trains. A train at a place is boxed on the other side of it from its
// signature, a train on the line midway. A box that would cover another, a place or a signature is moved: at a place
// further away from it in line with the others there, on the line to the nearest free spot in any direction.
internal sealed class TrainMapLayout(ShownStretches shown, double placeFontSize)
{
    private const double PlaceRadius = 5;
    private const double TrainFontSize = 12;
    private const double GlyphWidth = 0.62; // The average width of a character, as a part of the font size.
    private const double BoxPadding = 4;
    private const double BoxHeight = 17;
    private const double BoxGap = 2;
    private const double EdgePadding = 12;
    private const double SingleTrackWidth = 5;
    private const double ParallelTrackWidth = 4;
    private const double TrackGap = 6.5;
    private const double DashStep = 8;
    private const string DashPattern = "5 11";
    private const string UncoveredColor = "#b9b9c2";
    private const int MaxSteps = 100;
    private const int SideSteps = 8;

    private readonly List<Box> _taken = [.. shown.Places.SelectMany(place => new[] { CircleOf(place), LabelOf(place, placeFontSize) })];

    public TrainMapData ToData(IEnumerable<(TrainPosition Position, TrainOverviewRowData Row)> trains)
    {
        // Those at places first, so that they are next to their place.
        var boxes = trains.OrderBy(train => train.Row.IsOnLine).Select(train => TrainOf(train.Position, train.Row)).OfType<MapTrainData>().ToList();
        var left = _taken.Min(b => b.Left) - EdgePadding;
        var top = _taken.Min(b => b.Top) - EdgePadding;
        return new()
        {
            X = left,
            Y = top,
            Width = _taken.Max(b => b.Right) + EdgePadding - left,
            Height = _taken.Max(b => b.Bottom) + EdgePadding - top,
            PlaceFontSize = placeFontSize,
            TrainFontSize = TrainFontSize,
            Lines = [.. shown.Tracks.SelectMany(LinesOf)],
            Places = [.. shown.Places.Select(p => new MapPlaceData(p.X, p.Y, PlaceRadius, p.Signature, p.LabelX, p.LabelY, p.LabelAnchor))],
            Trains = boxes,
        };
    }

    // Null for a train that is not on the map, as at a place without track.
    private MapTrainData? TrainOf(TrainPosition position, TrainOverviewRowData row)
    {
        var number = $"{position.Train.Identity.Prefix} {position.Train.Identity.Number}".Trim();
        return position switch
        {
            TrainAtPlace at => shown.PlaceOf(at.Place.Id) is { } place ? TrainAt(place, TextAt(place, at.Next, number), row) : null,
            TrainBetweenPlaces between => shown.PlacesAlong(between) is { Count: > 1 } way ? TrainAlong(way, number, row) : null,
        };
    }

    private MapTrainData TrainAt(LayoutMapPlace place, string number, TrainOverviewRowData row)
    {
        const double edge = PlaceRadius + BoxGap;
        var isLabelBelow = place.LabelY > place.Y + PlaceRadius + placeFontSize / 2;
        return isLabelBelow
            ? ToData(row, number, FreeBox(BoxAt(place.X, place.Y - edge - BoxHeight, number), Away(-BoxGap)))
            : ToData(row, number, FreeBox(BoxAt(place.X, place.Y + edge, number), Away(BoxGap)));
    }

    // A train on its way, standing at a place or running through it, has an arrow the way it goes next, when that is on the map.
    private string TextAt(LayoutMapPlace place, OperationPlace? next, string number) =>
        next is not null && shown.PlaceOf(next.Id) is { } nextPlace && (nextPlace.X != place.X || nextPlace.Y != place.Y)
            ? WithArrow(number, nextPlace.X - place.X, nextPlace.Y - place.Y)
            : number;

    private MapTrainData TrainAlong(IReadOnlyList<LayoutMapPlace> way, string number, TrainOverviewRowData row)
    {
        var (x, y) = MiddleOf(way);
        var text = WithArrow(number, way[^1].X - way[0].X, way[^1].Y - way[0].Y);
        var box = BoxAt(x, y - BoxHeight / 2, text);
        return ToData(row, text, FreeBox(box, Around(box.Right - box.Left)));
    }

    private static MapTrainData ToData(TrainOverviewRowData row, string text, Box box) => new()
    {
        Key = row.Key,
        X = box.Left,
        Y = box.Top,
        Width = box.Right - box.Left,
        Height = box.Bottom - box.Top,
        Text = text,
        Title = string.Join('\n', [$"{row.Train}: {row.Where}", row.Destination, .. row.Notes]),
        IsOnLine = row.IsOnLine,
        IsDelayed = row.IsDelayed,
    };

    private static Box BoxAt(double centre, double top, string text)
    {
        var halfWidth = text.Length * TrainFontSize * GlyphWidth / 2 + BoxPadding;
        return new(centre - halfWidth, top, centre + halfWidth, top + BoxHeight);
    }

    // The box moved by the first of the moves that makes it clear of everything drawn, or not at all when none does.
    private Box FreeBox(Box box, IEnumerable<(double Dx, double Dy)> moves)
    {
        var free = moves.Select(move => box.MovedBy(move.Dx, move.Dy)).Where(moved => !_taken.Any(moved.Overlaps)).FirstOrDefault(box);
        _taken.Add(free);
        return free;
    }

    private static IEnumerable<(double Dx, double Dy)> Away(double step) =>
        Enumerable.Range(0, MaxSteps).Select(i => (0.0, i * step));

    // Up, down and to the sides, the shortest first.
    private static IEnumerable<(double Dx, double Dy)> Around(double width) =>
        Enumerable.Range(-SideSteps, 2 * SideSteps + 1)
            .SelectMany(i => Enumerable.Range(-MaxSteps, 2 * MaxSteps + 1).Select(j => (Dx: i * width / SideSteps, Dy: j * BoxGap)))
            .OrderBy(move => move.Dx * move.Dx + move.Dy * move.Dy);

    private static string WithArrow(string number, double dx, double dy) =>
        Math.Abs(dx) >= Math.Abs(dy)
            ? dx < 0 ? $"◀ {number}" : $"{number} ▶"
            : dy < 0 ? $"{number} ▲" : $"{number} ▼";

    // The point halfway along the way through the places.
    private static (double X, double Y) MiddleOf(IReadOnlyList<LayoutMapPlace> way)
    {
        var legs = way.Zip(way.Skip(1), (from, to) => (From: from, To: to, Length: LengthOf(from, to))).ToList();
        var remaining = legs.Sum(leg => leg.Length) / 2;
        foreach (var (from, to, length) in legs)
        {
            if (length > 0 && remaining <= length)
                return (from.X + (to.X - from.X) * remaining / length, from.Y + (to.Y - from.Y) * remaining / length);
            remaining -= length;
        }
        return (way[^1].X, way[^1].Y);
    }

    private IEnumerable<MapLineData> LinesOf(LayoutMapTrack track)
    {
        if (shown.PlaceOf(track.FromPlaceId) is not { } from || shown.PlaceOf(track.ToPlaceId) is not { } to) yield break;
        var colors = shown.ColorsOf(track);
        var length = Math.Max(1, LengthOf(from, to));
        var count = Math.Max(1, track.TracksCount);
        for (var i = 0; i < count; i++)
        {
            var offset = (i - (count - 1) / 2.0) * TrackGap;
            var dx = -(to.Y - from.Y) / length * offset;
            var dy = (to.X - from.X) / length * offset;
            yield return new(from.X + dx, from.Y + dy, to.X + dx, to.Y + dy,
                count == 1 ? SingleTrackWidth : ParallelTrackWidth, colors.Count > 0 ? colors[0] : UncoveredColor);
        }
        for (var i = 1; i < colors.Count; i++)
            yield return new(from.X, from.Y, to.X, to.Y, SingleTrackWidth, colors[i], DashPattern, (i - 1) * DashStep);
    }

    private static double LengthOf(LayoutMapPlace from, LayoutMapPlace to) =>
        Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2));

    private static Box CircleOf(LayoutMapPlace place) =>
        new(place.X - PlaceRadius, place.Y - PlaceRadius, place.X + PlaceRadius, place.Y + PlaceRadius);

    private static Box LabelOf(LayoutMapPlace place, double fontSize)
    {
        var width = place.Signature.Length * fontSize * GlyphWidth;
        var left = place.LabelAnchor switch
        {
            "start" => place.LabelX,
            "end" => place.LabelX - width,
            _ => place.LabelX - width / 2,
        };
        return new(left, place.LabelY - 0.8 * fontSize, left + width, place.LabelY + 0.2 * fontSize);
    }

    private readonly record struct Box(double Left, double Top, double Right, double Bottom)
    {
        public bool Overlaps(Box other) => Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

        public Box MovedBy(double dx, double dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
    }
}
