using Tellurian.Trains.Dispatch.Diagrams;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;
using ExitSide = Tellurian.Trains.Models.Layouts.ExitSide;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// On double track between two stations drawn with their tracks, a train has the track on its traffic side all the way:
// out of the one station, along the line and in to the other.
[TestClass]
public sealed class TrafficSideAsDrawnTests
{
    private const string Grey = "#969696";
    private const int UpperLead = 3;
    private const int LowerLead = 4;

    private static readonly OtherPlace Aby = new("Aby", "A") { Id = 1 };
    private static readonly OtherPlace Bby = new("Bby", "B") { Id = 2 };

    [TestMethod]
    [DataRow(TrafficSide.LeftHand, true, false, true)]
    [DataRow(TrafficSide.LeftHand, false, false, false)]
    [DataRow(TrafficSide.RightHand, true, false, false)]
    [DataRow(TrafficSide.RightHand, false, false, true)]
    [DataRow(TrafficSide.LeftHand, true, true, false)]
    [DataRow(TrafficSide.RightHand, true, true, true)]
    public void ATrainHasTheTrackOnItsTrafficSide_AllTheWay(TrafficSide side, bool isToTheRight, bool isOnOtherTrack, bool isUpper)
    {
        var topology = Topology(side);
        var (from, to) = isToTheRight ? (Aby, Bby) : (Bby, Aby);
        var train = new Trains.Train(new Trains.Company("SJ", "SJ"), new Identity("IC", 1)) { Id = 1 };

        var (content, _, _) = topology.ContentOf([],
        [
            new StationTrackUse(train, true, from, new Trains.StationTrack("1")) { Next = to },
            new LineTrackUse(train, false, from, to) { IsOnOtherTrack = isOnOtherTrack },
            new StationTrackUse(train, false, to, new Trains.StationTrack("1")) { Previous = from },
        ]);

        var (used, unused) = isUpper ? (UpperLead, LowerLead) : (LowerLead, UpperLead);
        foreach (var place in new[] { Aby, Bby })
        {
            Assert.AreEqual(SectionState.Reserved, content.StateOf(new TrackLeadSection(place.Id, used)), place.Name);
            Assert.AreEqual(SectionState.Free, content.StateOf(new TrackLeadSection(place.Id, unused)), place.Name);
        }

        var drawn = DispatchDiagramStyles.Ebicos900.Draw(topology, content).Shapes.OfType<DiagramLine>().Where(line => line.Color != Grey).ToList();
        var ends = drawn.SelectMany(line => new[] { (X: Math.Round(line.X1, 1), Y: Math.Round(line.Y1, 1)), (X: Math.Round(line.X2, 1), Y: Math.Round(line.Y2, 1)) })
            .GroupBy(end => end).Where(end => end.Count() == 1).ToList();
        Assert.HasCount(2, ends, "One unbroken way from station track to station track.");
    }

    private static LayoutTopology Topology(TrafficSide side) => new(
        [
            new(1, OperationLocationKind.Station, "Aby", "A", 0, 0, [new(1, 11, "1"), new(1, 12, "2")]) { TrackPlan = Station(1, 11, 12, isLineToTheRight: true) },
            new(2, OperationLocationKind.Station, "Bby", "B", 200, 0, [new(2, 21, "1"), new(2, 22, "2")]) { TrackPlan = Station(2, 21, 22, isLineToTheRight: false) },
        ],
        [new(1, 2, [new(1, 2, 1), new(1, 2, 2)], side, [], [])]);

    // Two station tracks, each leading to both tracks of the line. Looking out to the left, the lower one is on the left.
    private static TrackPlan Station(int id, int upperTrack, int lowerTrack, bool isLineToTheRight)
    {
        var way = isLineToTheRight ? 1 : -1;
        return new()
        {
            LocationId = id,
            Nodes = [new(1, 0, 50), new(2, 0, 0), new(3, way * 1000, 50), new(4, way * 1000, 0), new(5, way * 1500, 50), new(6, way * 1500, 0)],
            Segments =
            [
                new(1, 1, 3) { StationTrackId = upperTrack, Length = 1000, Y = 50 },
                new(2, 2, 4) { StationTrackId = lowerTrack, Length = 1000, Y = 0 },
                new(UpperLead, 3, 5) { Length = 500, Y = 50 },
                new(LowerLead, 3, 6) { Length = 510, Y = 25 },
                new(5, 4, 6) { Length = 500, Y = 0 },
                new(6, 4, 5) { Length = 510, Y = 25 },
            ],
            Passages = [new(3, 1, UpperLead), new(3, 1, LowerLead), new(4, 2, 5), new(4, 2, 6)],
            Exits =
            [
                new(5, isLineToTheRight ? ExitSide.Right : ExitSide.Left) { NeighbourId = 3 - id, TrackFromLeft = isLineToTheRight ? 1 : 2 },
                new(6, isLineToTheRight ? ExitSide.Right : ExitSide.Left) { NeighbourId = 3 - id, TrackFromLeft = isLineToTheRight ? 2 : 1 },
            ],
        };
    }
}
