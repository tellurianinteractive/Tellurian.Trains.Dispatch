using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams.Tests;

[TestClass]
public class EbicosStyleTests
{
    private const string Grey = "#969696";
    private const string Green = "#008000";
    private const string Red = "#FF0000";
    private const string Yellow = "#FFFF00";
    private const double Tolerance = 0.001;

    private static readonly StationTrackSection A1 = new(1, 11, "1");
    private static readonly StationTrackSection A2 = new(1, 12, "2");
    private static readonly LineTrackSection AB1 = new(1, 2, 1);
    private static readonly LineTrackSection AB2 = new(1, 2, 2);
    private static readonly LineTrackSection BC = new(2, 3, 1);
    private static readonly LineTrackSection BD = new(2, 4, 1);

    // A ═ B ─ C on one row, with B a block signal without tracks, and D right below B. Closer together than the boxes are wide.
    private static readonly LayoutTopology Topology = new(
        [
            new(1, OperationLocationKind.Station, "Aby", "A", 0, 0, [A1, A2]),
            new(2, OperationLocationKind.SignalControlled, "Bby", "B", 30, 0, []),
            new(3, OperationLocationKind.Station, "Cby", "C", 60, 0, [new(3, 31, "1")]),
            new(4, OperationLocationKind.Station, "Dby", "D", 30, 72, [new(4, 41, "1")]),
        ],
        [
            new(1, 2, [AB1, AB2], TrafficSide.LeftHand, [], []),
            new(2, 3, [BC], TrafficSide.LeftHand, [], []),
            new(2, 4, [BD], TrafficSide.LeftHand, [], []),
        ]);

    private static Diagram Draw(params DiagramTrain[] trains) => DrawWith([], trains);

    private static Diagram DrawWith(Dictionary<TrackSection, SectionState> states, params DiagramTrain[] trains) =>
        DispatchDiagramStyles.Ebicos900.Draw(Topology, new DiagramContent { States = states, Trains = trains });

    private static IReadOnlyList<DiagramRectangle> BoxesOf(Diagram diagram) =>
        [.. diagram.Shapes.OfType<DiagramRectangle>().Where(rectangle => rectangle.StrokeWidth > 0)];

    private static DiagramText TextOf(Diagram diagram, string text) =>
        diagram.Shapes.OfType<DiagramText>().Single(t => string.Concat(t.Text.Where(c => c is not ('▶' or '◀' or '▲' or '▼' or '\uFE0E'))) == text);

    [TestMethod]
    public void EverySectionHasTheColourOfItsState()
    {
        var lines = DrawWith(new() { [A2] = SectionState.Occupied, [BC] = SectionState.Reserved }).Shapes.OfType<DiagramLine>().ToList();

        Assert.AreSequenceEqual(new[] { Grey, Grey, Grey, Green }, lines.Take(4).Select(line => line.Color));
        Assert.AreSequenceEqual(new[] { Grey, Red, Grey, Grey }, lines.Skip(4).Select(line => line.Color));
    }

    [TestMethod]
    public void BoxesAreOnlyForPlacesWithTracksAndAreMovedApart()
    {
        var diagram = Draw();
        var boxes = BoxesOf(diagram);

        Assert.HasCount(3, boxes);
        for (var i = 0; i < boxes.Count; i++)
            for (var j = i + 1; j < boxes.Count; j++)
            {
                var both = boxes[i].Area.Including(boxes[j].Area);
                Assert.IsTrue(
                    both.Width > boxes[i].Area.Width + boxes[j].Area.Width || both.Height > boxes[i].Area.Height + boxes[j].Area.Height,
                    $"Box {i} covers box {j}.");
            }
    }

    [TestMethod]
    public void LinesMeetTheFramesOfTheBoxes()
    {
        var diagram = Draw();
        var boxes = BoxesOf(diagram);
        var lines = diagram.Shapes.OfType<DiagramLine>().ToList();

        Assert.AreEqual(boxes[0].Area.X + boxes[0].Area.Width, lines[0].X1, Tolerance);
        Assert.AreEqual(boxes[1].Area.X, lines[2].X2, Tolerance);
        Assert.AreEqual(boxes[2].Area.Y, lines[3].Y2, Tolerance);
        Assert.AreEqual(lines[3].X1, lines[3].X2, Tolerance);
    }

    // + is ahead of schedule and − behind it. The number keeps the colour of its section.
    [TestMethod]
    [DataRow(0, "±0", Green)]
    [DataRow(5, "−5", Yellow)]
    [DataRow(-2, "+2", Red)]
    [DataRow(59, "−59", Yellow)]
    [DataRow(60, "−1:00", Yellow)]
    [DataRow(125, "−2:05", Yellow)]
    [DataRow(-59, "+59", Red)]
    [DataRow(-60, "+1:00", Red)]
    public void TheMinutesAheadOrBehind_FollowTheNumber_InTheirOwnColour(int minutesLate, string expected, string color)
    {
        var diagram = DrawWith(new() { [A1] = SectionState.Occupied }, new DiagramTrain("123", A1) { DelayMinutes = minutesLate });

        var (number, minutes) = (TextOf(diagram, "123"), TextOf(diagram, expected));

        Assert.AreEqual(Red, number.Color);
        Assert.AreEqual(color, minutes.Color);
        Assert.IsLessThan(minutes.Bounds.X, number.Bounds.X + number.Bounds.Width);
    }

    [TestMethod]
    public void WhereATrainIsOnlyCleared_NoMinutesAreShown() =>
        Assert.DoesNotContain("±0", TextsOf(DrawWith(new() { [A1] = SectionState.Reserved }, new DiagramTrain("123", A1))));

    [TestMethod]
    public void NumberHasTheColourOfItsSection() =>
        Assert.AreEqual(Red, TextOf(DrawWith(new() { [A1] = SectionState.Occupied }, new DiagramTrain("123", A1)), "123").Color);

    [TestMethod]
    public void NumberIsAboveTheTrackToTheRightAndBelowItToTheLeft()
    {
        var y = Draw().Shapes.OfType<DiagramLine>().ElementAt(2).Y1;

        Assert.IsLessThan(y, TextOf(Draw(new DiagramTrain("123", BC) { TowardsLocationId = 3 }), "123").Y);
        Assert.IsGreaterThan(y, TextOf(Draw(new DiagramTrain("123", BC) { TowardsLocationId = 2 }), "123").Bounds.Y);
    }

    // Whichever way a train runs on double track, its number is not between the tracks.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void NumberIsOutsideDoubleTrack(int towards)
    {
        var diagram = Draw(new DiagramTrain("111", AB1) { TowardsLocationId = towards }, new DiagramTrain("222", AB2) { TowardsLocationId = towards });
        var lines = diagram.Shapes.OfType<DiagramLine>().ToList();

        Assert.IsLessThan(lines[1].Y1, lines[0].Y1);
        Assert.IsLessThan(lines[0].Y1, TextOf(diagram, "111").Y);
        Assert.IsGreaterThan(lines[1].Y1, TextOf(diagram, "222").Bounds.Y);
    }

    // The longest number there is, on every track and both ways.
    [TestMethod]
    [DataRow(null)]
    [DataRow(2)]
    public void NumberInABoxIsClearOfTheFrameAndOfOtherTexts(int? towards)
    {
        var diagram = Draw(
            new DiagramTrain("12345", A1) { TowardsLocationId = towards, DelayMinutes = 10 },
            new DiagramTrain("54321", A2) { TowardsLocationId = towards, DelayMinutes = 10 });
        var box = BoxesOf(diagram)[0].Area;
        var designations = diagram.Shapes.OfType<DiagramText>().Where(t => t.Text == "1").Take(1).Append(TextOf(diagram, "2")).ToList();

        foreach (var number in diagram.Shapes.OfType<DiagramText>().Where(t => t.Text.Contains("12345", StringComparison.Ordinal) || t.Text.Contains("54321", StringComparison.Ordinal) || t.Text == "−10"))
        {
            Assert.AreEqual(box, box.Including(number.Bounds));
            foreach (var designation in designations)
                Assert.IsLessThanOrEqualTo(number.Bounds.X, designation.Bounds.X + designation.Bounds.Width);
        }
    }

    [TestMethod]
    public void NumberIsUprightOnAnUprightLine() =>
        Assert.AreEqual(90, TextOf(Draw(new DiagramTrain("123", BD) { TowardsLocationId = 2 }), "123").Angle, Tolerance);

    // B is to the right of A, and D is below B. On the upright line, the number is read downwards.
    [TestMethod]
    [DataRow(1, 2, "123▶")]
    [DataRow(3, 2, "◀123")]
    [DataRow(4, 2, "123▲")]
    [DataRow(1, null, "123")]
    [DataRow(1, 99, "123")]
    public void ArrowAtAPlaceIsTheWayTheTrainLeavesIt(int at, int? towards, string expected) =>
        Assert.Contains(expected, TextsOf(Draw(new DiagramTrain("123", Topology.PlaceOf(at)!.Tracks[0]) { TowardsLocationId = towards })));

    [TestMethod]
    [DataRow(1, 2, 2, "123▶")]
    [DataRow(1, 2, 1, "◀123")]
    [DataRow(2, 4, 4, "123▶")]
    [DataRow(2, 4, 2, "◀123")]
    public void ArrowOnALineIsTheWayTheTrainGoes(int from, int to, int towards, string expected) =>
        Assert.Contains(expected, TextsOf(Draw(new DiagramTrain("123", Topology.LineBetween(from, to)!.Tracks[0]) { TowardsLocationId = towards })));

    [TestMethod]
    [DataRow(2, "123▶")]
    [DataRow(1, "◀123")]
    public void ArrowIsBesideTheNumberAndNotTheDelay(int towards, string expected) =>
        Assert.Contains(expected, TextsOf(Draw(new DiagramTrain("123", AB1) { TowardsLocationId = towards, DelayMinutes = 5 })));

    // B is to the right of A, to the left of C and above D.
    [TestMethod]
    [DataRow(1, 2, "123◀")]
    [DataRow(3, 2, "▶123")]
    [DataRow(4, 2, "▼123")]
    [DataRow(1, null, "123")]
    public void ArrowWhereATrainEndsIsAtTheSideItCameFrom(int at, int? comesFrom, string expected) =>
        Assert.Contains(expected, TextsOf(Draw(new DiagramTrain("123", Topology.PlaceOf(at)!.Tracks[0]) { ComesFromLocationId = comesFrom, DelayMinutes = 5 })));

    // Only A and B are drawn: C is to the right of B, and D is below it. One of those is where the train goes to or comes from.
    [TestMethod]
    [DataRow(null, 4, "123▼")]
    [DataRow(null, 3, "123▶")]
    [DataRow(3, null, "123◀")]
    [DataRow(4, null, "▲123")]
    public void ArrowIsAlsoForPlacesBeyondThePartDrawn(int? comesFrom, int? towards, string expected)
    {
        var track = new StationTrackSection(2, 21, "1");
        var part = new LayoutTopology([Topology.PlaceOf(1)!, Topology.PlaceOf(2)! with { Tracks = [track] }], [Topology.LineBetween(1, 2)!]);
        var content = new DiagramContent { Trains = [new("123", track) { ComesFromLocationId = comesFrom, TowardsLocationId = towards }] };

        var diagram = DispatchDiagramStyles.Ebicos900PartOf(Topology).Draw(part, content);

        Assert.Contains(expected, TextsOf(diagram));
        Assert.HasCount(2, BoxesOf(diagram));
        Assert.Contains("123", TextsOf(DispatchDiagramStyles.Ebicos900.Draw(part, content)), "Not known without the whole topology.");
    }

    [TestMethod]
    public void ATrainThatGoesOnHasItsArrowTheWayItLeaves() =>
        Assert.Contains("123▶", TextsOf(Draw(new DiagramTrain("123", A1) { TowardsLocationId = 2, ComesFromLocationId = 2 })));

    [TestMethod]
    public void AreaOfATrainIsWhereItsNumberIs()
    {
        var first = new DiagramTrain("1", A1);
        var second = new DiagramTrain("2", A1);
        var other = new DiagramTrain("3", BC) { TowardsLocationId = 3 };
        var content = new DiagramContent { Trains = [first, other, second] };

        var areas = DispatchDiagramStyles.TrainAreasOf(Topology, content);

        Assert.AreSequenceEqual(new[] { first, second }, areas[0].Trains);
        Assert.AreEqual(TextOf(DispatchDiagramStyles.Ebicos900.Draw(Topology, content), "3").Bounds, areas.Single(area => area.Trains.Contains(other)).Area);
    }

    private static IEnumerable<string> TextsOf(Diagram diagram) => diagram.Shapes.OfType<DiagramText>().Select(t => t.Text.Replace("\uFE0E", "", StringComparison.Ordinal));

    [TestMethod]
    public void TrainsOnTheSameSectionAreWrittenAfterEachOther()
    {
        var diagram = Draw(new DiagramTrain("111", A1) { DelayMinutes = -4 }, new DiagramTrain("222", A1) { DelayMinutes = 3 });

        string[] inOrder = ["111", "+4", "222", "−3"];
        var texts = inOrder.Select(text => TextOf(diagram, text).Bounds).ToList();

        Assert.IsTrue(texts.Zip(texts.Skip(1)).All(pair => pair.First.X + pair.First.Width <= pair.Second.X + 1), "In order, without covering each other.");
    }

    [TestMethod]
    public void TrainOutsideTheDiagramIsNotDrawn()
    {
        var diagram = Draw(new DiagramTrain("123", new LineTrackSection(8, 9, 1)), new DiagramTrain("456", new StationTrackSection(9, 1, "1")));

        Assert.HasCount(Draw().Shapes.Count, diagram.Shapes);
    }

    [TestMethod]
    public void EmptyTopologyIsDrawnEmpty() =>
        Assert.IsEmpty(DispatchDiagramStyles.Ebicos900.Draw(new LayoutTopology([], []), DiagramContent.Empty).Shapes);
}
