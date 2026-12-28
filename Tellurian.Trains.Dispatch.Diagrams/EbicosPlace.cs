using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

// A place as it is drawn: a box around its tracks, or just a break in the line when it has none.
internal sealed class EbicosPlace(TopologyPlace place)
{
    public const double TrackSpacing = 28;
    public const double NameSize = 14;
    public const double NameGap = 5;
    private const double BoxHalfWidth = 52;
    private const double Padding = 4;
    private const double TrackInset = 7;
    private const double DesignationInset = 7;
    private const double DesignationWidth = 24;
    private const double BreakHalfWidth = 3;
    private const double GlyphWidth = 0.62; // The average width of a character, as a part of the font size.

    public TopologyPlace Place { get; } = place;
    public bool IsBox => Place.Tracks.Count > 0;
    public double X { get; set; }
    public double Y { get; set; }
    public double HalfWidth => Plan?.HalfWidth ?? (IsBox ? BoxHalfWidth : BreakHalfWidth);
    public double HalfHeight { get; private set; } = place.Tracks.Count > 0 ? place.Tracks.Count * TrackSpacing / 2 + Padding : BreakHalfWidth;

    // What it takes to each side with its name.
    public double Reach => Math.Max(HalfWidth, Place.Signature.Length * NameSize * GlyphWidth / 2);
    public double ReachAbove => HalfHeight + NameGap + NameSize;

    // How its tracks are joined, when that is drawn; otherwise they are straight lines across the box.
    public EbicosTrackPlan? Plan
    {
        get;
        set
        {
            field = value;
            if (value is not null) HalfHeight = value.HalfHeight + TrackSpacing / 2 + Padding;
        }
    }

    // The level part of a track. Its designation is at the left end, and the number of its train along the rest of it.
    public (Point Left, Point Right) TrackAt(int index)
    {
        if (Plan?.LevelPartOf(Place.Tracks[index].StationTrackId) is var (from, to))
        {
            var middle = new Point(X, Y);
            return from.X <= to.X ? (middle + from, middle + to) : (middle + to, middle + from);
        }
        var y = Y + (index - (Place.Tracks.Count - 1) / 2.0) * TrackSpacing;
        return (new(X - HalfWidth + TrackInset, y), new(X + HalfWidth - TrackInset, y));
    }

    public Point DesignationAt(int index) => TrackAt(index).Left + new Point(DesignationInset, 0);

    public Point NumberAt(int index) => TrackAt(index) is var (left, right) ? (left + new Point(DesignationWidth, 0) + right) * 0.5 : default;

    // Makes the box high enough for lines that meet it this far from its middle.
    public void MakeRoomFor(double offset)
    {
        const double margin = 10;
        if (IsBox) HalfHeight = Math.Max(HalfHeight, Math.Abs(offset) + margin);
    }
}
