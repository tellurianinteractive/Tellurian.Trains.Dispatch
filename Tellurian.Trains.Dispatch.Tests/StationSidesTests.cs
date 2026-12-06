using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

// The lines of a station laid out as a viewer sees them, from the track stretches' exit sides, as at Mohult:
// Nättelund on the left, and Sura by (near) and Rise (far) on the right.
[TestClass]
public sealed class StationSidesTests
{
    private static readonly Company Company = new("Test", "T");

    [TestMethod]
    public void TheLines_AreLaidOutFromLeftToRightWithTheNearestNextToTheStation()
    {
        var (mohult, nattelund, suraBy, rise, sections) = Layout(ExitSide.Left, ExitSide.Right, ExitSide.Right);
        var directions = new StationDirections(mohult, sections);

        var sides = directions.SidesOf([rise, nattelund, suraBy]);

        Assert.AreEqual("Left: Nlu | Right: Sby Rse", Describe(sides));
    }

    [TestMethod]
    public void OnTheLeft_TheFarthestComesFirst()
    {
        var (mohult, nattelund, suraBy, rise, sections) = Layout(ExitSide.Right, ExitSide.Left, ExitSide.Left);
        var directions = new StationDirections(mohult, sections);

        var sides = directions.SidesOf([nattelund, suraBy, rise]);

        Assert.AreEqual("Left: Rse Sby | Right: Nlu", Describe(sides));
    }

    [TestMethod]
    public void WithoutSides_TheLinesAreOrderedByName()
    {
        var (mohult, nattelund, suraBy, rise, sections) = Layout(ExitSide.Unknown, ExitSide.Unknown, ExitSide.Unknown);
        var directions = new StationDirections(mohult, sections);

        var sides = directions.SidesOf([suraBy, rise, nattelund]);

        Assert.AreEqual("Unknown: Nlu Rse Sby", Describe(sides));
    }

    [TestMethod]
    public void TheSide_OfANeighbourIsThatOfItsLine()
    {
        var (mohult, nattelund, _, rise, sections) = Layout(ExitSide.Left, ExitSide.Right, ExitSide.Right);
        var directions = new StationDirections(mohult, sections);

        Assert.AreEqual(ExitSide.Left, directions.SideOf(nattelund));
        Assert.AreEqual(ExitSide.Right, directions.SideOf(rise));
    }

    private static string Describe(IReadOnlyList<StationSide> sides) =>
        string.Join(" | ", sides.Select(s => $"{s.Side}: {string.Join(" ", s.Places.Select(p => p.Signature))}"));

    // Mohult with a line to each of Nättelund (5 km), Sura by (2 km) and Rise (8 km), leaving on the given sides.
    private static (Station Mohult, Station Nattelund, Station SuraBy, Station Rise, List<TrainSection> Sections) Layout(
        ExitSide toNattelund, ExitSide toSuraBy, ExitSide toRise)
    {
        var mohult = new Station("Mohult", "Mot") { Id = 0, Tracks = [new StationTrack("1")] };
        var nattelund = new Station("Nättelund", "Nlu") { Id = 0, Tracks = [new StationTrack("1")] };
        var suraBy = new Station("Sura by", "Sby") { Id = 0, Tracks = [new StationTrack("1")] };
        var rise = new Station("Rise", "Rse") { Id = 0, Tracks = [new StationTrack("1")] };
        var sections = new List<TrainSection>
        {
            Section(mohult, nattelund, new TrackStretch(mohult, nattelund) { Id = 0, Length = 5000, StartSide = toNattelund }),
            Section(mohult, suraBy, new TrackStretch(mohult, suraBy) { Id = 0, Length = 2000, StartSide = toSuraBy }),
            Section(mohult, rise, new TrackStretch(rise, mohult) { Id = 0, Length = 8000, EndSide = toRise }),
        };
        return (mohult, nattelund, suraBy, rise, sections);
    }

    private static TrainSection Section(Station from, Station to, TrackStretch stretch)
    {
        var train = new Train(Company, new Identity("P", 1)) { Id = 0 };
        var departure = new TrainStationCall(train, from, new CallTime { DepartureTime = TimeSpan.FromHours(10) })
        {
            Id = 0, PlannedTrack = from.Tracks[0], IsDeparture = true, SequenceNumber = 1,
        };
        var arrival = new TrainStationCall(train, to, new CallTime { ArrivalTime = TimeSpan.FromHours(11) })
        {
            Id = 0, PlannedTrack = to.Tracks[0], IsArrival = true, SequenceNumber = 2,
        };
        return TrainSection.Create(new TrainSectionDefinition(departure, arrival, TrainSectionKind.Normal)
        {
            FromStation = from,
            ToStation = to,
            TrackStretches = [stretch],
        }).Value!;
    }
}
