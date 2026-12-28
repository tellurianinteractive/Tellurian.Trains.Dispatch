using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams.Tests;

// A place drawn with its tracks as they are joined in the layout drawing.
[TestClass]
public class JoinedTracksTests
{
    private const string Grey = "#969696";
    private const string Green = "#008000";
    private const string Red = "#FF0000";
    private const int LeadToTheLoop = 2;
    private const double Tolerance = 0.001;

    private static readonly StationTrackSection B1 = new(2, 21, "1");
    private static readonly StationTrackSection B2 = new(2, 22, "2");
    private static readonly LineTrackSection AB = new(1, 2, 1);
    private static readonly LineTrackSection BC = new(2, 3, 1);

    // Track 1 straight through, track 2 a loop above it, and a siding below that no train is planned on.
    // The drawing has Aby on its left and Cby on its right.
    private static TrackPlan LoopStation(bool isLoopLinked = true) => new()
    {
        LocationId = 2,
        Nodes = [new(1, 0, 0), new(2, 500, 0), new(3, 2500, 0), new(4, 3000, 0), new(5, 1000, 0), new(6, 2000, -50)],
        Segments =
        [
            new(1, 1, 2) { Length = 500 },
            new(LeadToTheLoop, 3, 4) { Length = 500 },
            new(3, 2, 5) { StationTrackId = 21, Length = 500 },
            new(4, 5, 3) { StationTrackId = 21, Length = 1500 },
            new(5, 2, 3) { StationTrackId = isLoopLinked ? 22 : null, Length = 2010, Y = 50 },
            new(6, 5, 6) { Length = 1000, Y = -50 },
        ],
        Passages = [new(2, 1, 3), new(2, 1, 5), new(5, 3, 4), new(5, 3, 6), new(3, 4, 2), new(3, 5, 2)],
        Exits = [new(1, ExitSide.Left) { NeighbourId = 1 }, new(4, ExitSide.Right) { NeighbourId = 3 }],
    };

    private static LayoutTopology Topology(TrackPlan plan, double xOfA = 0, double xOfC = 200) => new(
        [
            new(1, OperationLocationKind.Station, "Aby", "A", xOfA, 0, [new(1, 11, "1")]),
            new(2, OperationLocationKind.Station, "Bby", "B", 100, 0, [B1, B2]) { TrackPlan = plan },
            new(3, OperationLocationKind.Station, "Cby", "C", xOfC, 0, [new(3, 31, "1")]),
        ],
        [new(1, 2, [AB], TrafficSide.LeftHand, [], []), new(2, 3, [BC], TrafficSide.LeftHand, [], [])]);

    private static Diagram Draw(LayoutTopology topology, params (TrackSection Section, SectionState State)[] states) =>
        DispatchDiagramStyles.Ebicos900.Draw(topology, new() { States = states.ToDictionary(state => state.Section, state => state.State) });

    private static DiagramRectangle BoxOfB(Diagram diagram) => diagram.Shapes.OfType<DiagramRectangle>().Where(rectangle => rectangle.StrokeWidth > 0).OrderBy(box => box.Area.X).ElementAt(1);

    private static List<DiagramLine> LinesInB(Diagram diagram)
    {
        var box = BoxOfB(diagram).Area.Expanded(Tolerance, Tolerance);
        return [.. diagram.Shapes.OfType<DiagramLine>().Select(line => (Line: line, line.Bounds))
            .Where(line => line.Bounds.X >= box.X && line.Bounds.Y >= box.Y && line.Bounds.X + line.Bounds.Width <= box.X + box.Width && line.Bounds.Y + line.Bounds.Height <= box.Y + box.Height)
            .Select(line => line.Line)];
    }

    private static double YOf(Diagram diagram, string designation)
    {
        var box = BoxOfB(diagram).Area;
        return diagram.Shapes.OfType<DiagramText>().Single(text => text.Text == designation && text.X > box.X && text.X < box.X + box.Width).Y;
    }

    [TestMethod]
    public void TheLoopIsJoinedToTheMainTrackAndTheSidingIsLeftOut()
    {
        var lines = LinesInB(Draw(Topology(LoopStation())));

        Assert.HasCount(2, lines.Where(line => line.Y1 != line.Y2).ToList(), "up to the loop and down from it");
        Assert.AreEqual(2, lines.SelectMany(line => new[] { line.Y1, line.Y2 }).Select(y => Math.Round(y, 1)).Distinct().Count(), "a row for each track");
    }

    [TestMethod]
    public void TheTrackReachesTheLinesOnBothSides()
    {
        var diagram = Draw(Topology(LoopStation()));
        var box = BoxOfB(diagram).Area;
        var lines = LinesInB(diagram);

        Assert.IsTrue(lines.Any(line => Math.Abs(Math.Min(line.X1, line.X2) - box.X) < Tolerance));
        Assert.IsTrue(lines.Any(line => Math.Abs(Math.Max(line.X1, line.X2) - box.X - box.Width) < Tolerance));
    }

    [TestMethod]
    public void ATrackThatIsReservedOnTheWayToTheLineIsGreen()
    {
        var lines = LinesInB(Draw(Topology(LoopStation()), (B2, SectionState.Occupied), (new TrackLeadSection(2, LeadToTheLoop), SectionState.Reserved), (BC, SectionState.Reserved)));

        Assert.IsTrue(lines.Where(line => line.Color == Red).All(line => lines.Where(other => other.Color == Green).All(other => Math.Min(other.X1, other.X2) >= Math.Max(line.X1, line.X2) - Tolerance)), "the way out begins where the loop ends");
        Assert.Contains(Grey, lines.Select(line => line.Color));
    }

    [TestMethod]
    public void APlaceDrawnTheOtherWayRoundIsTurned()
    {
        var asDrawn = Draw(Topology(LoopStation()));
        var turned = Draw(Topology(LoopStation(), xOfA: 200, xOfC: 0));

        Assert.IsLessThan(YOf(asDrawn, "1"), YOf(asDrawn, "2"), "the loop is above");
        Assert.IsGreaterThan(YOf(turned, "1"), YOf(turned, "2"), "seen from the other side, it is below");
    }

    [TestMethod]
    public void TracksAreStraightUntilAllAreLinked()
    {
        var lines = LinesInB(Draw(Topology(LoopStation(isLoopLinked: false))));

        Assert.HasCount(2, lines);
        Assert.IsTrue(lines.TrueForAll(line => line.Y1 == line.Y2));
    }
}
