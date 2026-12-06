using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

// The panes per neighbour at Mohult: Nättelund to the left, Sura by and Rise to the right, or flipped.
[TestClass]
public sealed class PaneOrderTests
{
    private static readonly PlaceData Nattelund = new("Nlu", "Nättelund", true);
    private static readonly PlaceData SuraBy = new("Sub", "Sura by", false);
    private static readonly PlaceData Rise = new("Rse", "Rise", true);

    private static readonly DispatcherData Mohult = new()
    {
        Id = 9,
        Signature = "Mot",
        StationName = "Mohult",
        Self = "/api/v1/dispatchers/9",
        Events = "/api/v1/events?dispatcherId=9",
        Sides =
        [
            new PaneSideData { Side = "Left", Panes = [Nattelund] },
            new PaneSideData { Side = "Right", Panes = [SuraBy, Rise] },
        ],
        Arrivals = [Section(1, Rise), Section(2, Nattelund), Section(3, SuraBy)],
        Departures = [],
    };

    [TestMethod]
    public void TheOrder_ReadsLikeTheLayout()
    {
        Assert.AreEqual("Nättelund – Sura by/Rise", Mohult.PaneOrderText(flipped: false));
        Assert.AreEqual("Rise/Sura by – Nättelund", Mohult.PaneOrderText(flipped: true));
    }

    [TestMethod]
    public void TheLists_FollowThePanes()
    {
        Assert.AreEqual("Nlu Sub Rse", Signatures(Mohult.ListsFor(StationView.ByNeighbour, flipped: false)));
        Assert.AreEqual("Rse Sub Nlu", Signatures(Mohult.ListsFor(StationView.ByNeighbour, flipped: true)));
    }

    [TestMethod]
    public void TheOrders_AreOfferedWithTheCurrentOneChosen()
    {
        var flipped = Mohult.ToDisplayData(StationView.ByNeighbour, flipped: true, Translations.For("sv", []));
        var combined = Mohult.ToDisplayData(StationView.All, flipped: false, Translations.For("sv", []));

        Assert.AreEqual("Nättelund – Sura by/Rise | Rise/Sura by – Nättelund*", string.Join(" | ", flipped.PaneOrders.Select(c => $"{c.Text}{(c.IsSelected ? "*" : "")}")));
        Assert.AreEqual("Rise Sura by Nättelund", string.Join(" ", flipped.Lists.Select(l => l.Heading)));
        Assert.IsEmpty(combined.PaneOrders, "The combined list has no order to choose.");
    }

    private static string Signatures(IReadOnlyList<TrainList> lists) => string.Join(" ", lists.Select(l => l.Place!.Signature));

    private static TrainSectionData Section(int id, PlaceData neighbour) => new()
    {
        Id = id,
        Train = $"TR P {id}",
        TrainState = "Planned",
        State = "None",
        From = neighbour.Signature,
        To = "Mot",
        DepartureTrack = "1",
        ArrivalTrack = "1",
        ScheduledDeparture = "10:00",
        ScheduledArrival = "10:10",
        CurrentTrackStretch = 0,
        TotalTrackStretches = 1,
        Actions = [],
        Neighbour = neighbour,
        Direction = neighbour,
        Sequence = id,
    };
}
