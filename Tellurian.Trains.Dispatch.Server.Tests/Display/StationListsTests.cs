using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

/// <summary>
/// The three views of a station's trains, at station A of a layout where the lines to C and to D share the stretch
/// to the junction B, and a line runs to E on the other side.
/// </summary>
[TestClass]
public sealed class StationListsTests
{
    private static readonly PlaceData B = new("B", "Bergby", false);
    private static readonly PlaceData C = new("C", "Cedertorp", true);
    private static readonly PlaceData D = new("D", "Dalby", true);
    private static readonly PlaceData E = new("E", "Ekeby", true);

    private static readonly DispatcherData A = new()
    {
        Id = 1,
        Signature = "A",
        StationName = "Ahlby",
        Self = "/api/v1/dispatchers/1",
        Events = "/api/v1/events?dispatcherId=1",
        Arrivals =
        [
            Section(1, "D", "A", neighbour: D, direction: B, sequence: 2),
            Section(2, "E", "A", neighbour: E, direction: E, sequence: 4),
        ],
        Departures =
        [
            Section(3, "A", "C", neighbour: C, direction: B, sequence: 1),
            Section(4, "A", "E", neighbour: E, direction: E, sequence: 3),
        ],
    };

    [TestMethod]
    public void AllTrains_AreInOneListInTheOrderOfTheirTimeAtTheStation()
    {
        var list = A.ListsFor(StationView.All).Single();

        Assert.IsNull(list.Place);
        Assert.AreEqual("3 1 4 2", Ids(list));
    }

    [TestMethod]
    public void ByDirection_TrainsOverASharedStretchAreInOneList()
    {
        var lists = A.ListsFor(StationView.ByDirection);

        Assert.HasCount(2, lists);
        var towardsB = lists.Single(l => l.Place == B);
        Assert.AreEqual("3 1", Ids(towardsB));
        Assert.AreEqual("C D", string.Join(" ", towardsB.Neighbours.Select(n => n.Signature)), "The direction leads to C and D.");
    }

    [TestMethod]
    public void ByNeighbour_EachNeighbourHasItsOwnList()
    {
        var lists = A.ListsFor(StationView.ByNeighbour);

        Assert.AreEqual("C D E", string.Join(" ", lists.Select(l => l.Place!.Signature)), "Lists are in the order of the neighbours' names.");
        Assert.AreEqual("4 2", Ids(lists.Single(l => l.Place == E)));
    }

    [TestMethod]
    public void AnItem_ShowsTheTimeAndTrackAtTheStation()
    {
        var items = A.Items;
        var arrival = items.Single(i => i.Section.Id == 1);
        var departure = items.Single(i => i.Section.Id == 3);

        Assert.AreEqual("10:01", arrival.Time);
        Assert.AreEqual("2", arrival.Track);
        Assert.AreEqual("10:00", departure.Time);
        Assert.AreEqual("1", departure.Track);
    }

    [TestMethod]
    public void ATrainThatNeverComesToTheStation_HasNoTrackThere()
    {
        // A train ending at an unmanned place along the line is among the arrivals of the dispatcher at the end.
        var leaving = new TrainListItem(Section(5, "E", "U", neighbour: E, direction: E, sequence: 5), IsArrival: true, StationSignature: "A");

        Assert.IsNull(leaving.Track);
    }

    [TestMethod]
    public void ViewNames_AreReadFromTheAddress()
    {
        Assert.AreEqual(StationView.All, StationView.FromQueryValue(null));
        Assert.AreEqual(StationView.ByDirection, StationView.FromQueryValue("direction"));
        Assert.AreEqual(StationView.ByNeighbour, StationView.FromQueryValue("neighbour"));
        Assert.IsNull(StationView.FromQueryValue("unknown"));
    }

    [TestMethod]
    public void ByDirection_TheListIsHeadedByTheDirectionAndWhereItLeads()
    {
        var towardsB = A.ToDisplayData(StationView.ByDirection, flipped: false, Translations.For("sv", [])).Lists[0];

        Assert.AreEqual("Mot Bergby", towardsB.Heading);
        Assert.AreEqual("Cedertorp, Dalby", towardsB.SubHeading);
    }

    private static string Ids(TrainList list) => string.Join(" ", list.Items.Select(i => i.Section.Id));

    private static TrainSectionData Section(int id, string from, string to, PlaceData neighbour, PlaceData direction, int sequence) => new()
    {
        Id = id,
        Train = $"TR P {id}",
        TrainState = "Planned",
        State = "None",
        From = from,
        To = to,
        DepartureTrack = "1",
        ArrivalTrack = "2",
        ScheduledDeparture = "10:00",
        ScheduledArrival = "10:01",
        CurrentTrackStretch = 0,
        TotalTrackStretches = 1,
        Actions = [],
        Neighbour = neighbour,
        Direction = direction,
        Sequence = sequence,
    };
}
