using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

// A place as it is drawn: a box around its tracks, or just a break in the line when it has none.
internal sealed class EbicosPlace(TopologyPlace place)
{
    public const double TrackSpacing = 28;
    public const double NameSize = 14;
    public const double NameGap = 5;
    private const double BoxHalfWidth = 48;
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
    public double HalfWidth => IsBox ? BoxHalfWidth : BreakHalfWidth;
    public double HalfHeight { get; private set; } = place.Tracks.Count > 0 ? place.Tracks.Count * TrackSpacing / 2 + Padding : BreakHalfWidth;

    // What it takes to each side with its name.
    public double Reach => Math.Max(HalfWidth, Place.Signature.Length * NameSize * GlyphWidth / 2);
    public double ReachAbove => HalfHeight + NameGap + NameSize;

    // The designation of a track is at its left end, and the number of its train along the rest of it.
    public double TrackLeft => X - HalfWidth + TrackInset;
    public double TrackRight => X + HalfWidth - TrackInset;
    public double DesignationX => TrackLeft + DesignationInset;
    public double NumberX => (TrackLeft + DesignationWidth + TrackRight) / 2;

    public double TrackY(int index) => Y + (index - (Place.Tracks.Count - 1) / 2.0) * TrackSpacing;

    // Makes the box high enough for lines that meet it this far from its middle.
    public void MakeRoomFor(double offset)
    {
        const double margin = 10;
        if (IsBox) HalfHeight = Math.Max(HalfHeight, Math.Abs(offset) + margin);
    }
}
