using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

// Where a train in a station's list comes from or runs to, and the dispatcher it is cleared with.
[TestClass]
public sealed class TrainListItemTests
{
    private static readonly PlaceData Spiten = new("Spn", "Spiten", true);
    private static readonly PlaceData Tremetsrud = new("Tre", "Tremetsrud", false);
    private static readonly PlaceData Rise = new("Rse", "Rise", true);
    private static readonly PlaceData Rotebro = new("R", "Rotebro", true);
    private static readonly PlaceData Gardsjo = new("Gdö", "Gårdsjö", true);
    private static readonly PlaceData Goransberg = new("Gbg", "Göransberg", true);
    private static readonly PlaceData Nattelund = new("Nlu", "Nättelund", true);
    private static readonly PlaceData Fullerup = new("Ful", "Fullerup", true);
    private static readonly PlaceData IndustriSyd = new("Isy", "Industri syd", false);

    [TestMethod]
    public void ATrainEndingAlongTheLine_RunsThereAndIsClearedWithTheDispatcherBeyond()
    {
        var item = new TrainListItem(Section(otherEnd: Tremetsrud, neighbour: Spiten), IsArrival: false, StationSignature: "Rse");

        Assert.AreEqual(Tremetsrud, item.OtherEnd);
        Assert.AreEqual(Spiten, item.ClearedWith);
    }

    [TestMethod]
    public void ATrainTheStationClearsAlone_IsClearedInternally()
    {
        // Fullerup works the line to Industri syd: the neighbour is Fullerup itself.
        var item = new TrainListItem(Section(otherEnd: IndustriSyd, neighbour: Fullerup), IsArrival: false, StationSignature: "Ful");

        Assert.IsTrue(item.IsClearedInternally);
        Assert.IsNull(item.ClearedWith, "Not cleared with Fullerup.");
    }

    [TestMethod]
    public void ATrainNotYetManned_IsShownAsNotManned()
    {
        var notManned = new TrainListItem(Section(otherEnd: Spiten, neighbour: Spiten), IsArrival: false, StationSignature: "Rse");
        var manned = notManned with { Section = notManned.Section with { TrainState = "Manned" } };
        var requested = notManned with { Section = notManned.Section with { State = "Requested" } };

        Assert.IsTrue(notManned.IsNotManned);
        Assert.IsFalse(manned.IsNotManned);
        Assert.IsFalse(requested.IsNotManned, "Once something is done in the section, its state tells.");
    }

    [TestMethod]
    public void ATrainToTheNextDispatcher_IsNotShownAsClearedWithAnother()
    {
        var item = new TrainListItem(Section(otherEnd: Spiten, neighbour: Spiten), IsArrival: false, StationSignature: "Rse");

        Assert.AreEqual(Spiten, item.OtherEnd);
        Assert.IsNull(item.ClearedWith);
    }

    [TestMethod]
    public void AtTheDispatcherBeyond_ItShowsWhereTheTrainEnds()
    {
        // Spiten has the train from Rise to Tremetsrud among its arrivals; it never comes to Spiten.
        var item = new TrainListItem(Section(otherEnd: Tremetsrud, neighbour: Rise), IsArrival: true, StationSignature: "Spn");

        Assert.AreEqual(Rise, item.OtherEnd);
        Assert.AreEqual(Tremetsrud, item.Elsewhere);
        Assert.IsNull(item.ClearedWith);
    }

    [TestMethod]
    public void ATrainComingToTheStation_EndsNowhereElse()
    {
        var item = new TrainListItem(Section(otherEnd: Spiten, neighbour: Rise), IsArrival: true, StationSignature: "Spn");

        Assert.IsNull(item.Elsewhere);
    }

    [TestMethod]
    public void ADeparture_ShowsTheFinalDestinationViaTheNextStation()
    {
        var item = new TrainListItem(Section(otherEnd: Rotebro, neighbour: Rotebro) with { TrainDestination = Nattelund }, IsArrival: false, StationSignature: "Gdö");

        Assert.AreEqual(Nattelund, item.Terminus);
        Assert.AreEqual(Rotebro, item.Via);
    }

    [TestMethod]
    public void AnArrival_ShowsWhereTheTrainStartedViaThePreviousStation()
    {
        var item = new TrainListItem(Section(otherEnd: Rotebro, neighbour: Gardsjo) with { FromPlace = Gardsjo, TrainOrigin = Goransberg }, IsArrival: true, StationSignature: "R");

        Assert.AreEqual(Goransberg, item.Terminus);
        Assert.AreEqual(Gardsjo, item.Via);
    }

    [TestMethod]
    public void ATrainEndingAtTheNextStation_IsNotShownVia()
    {
        var item = new TrainListItem(Section(otherEnd: Rotebro, neighbour: Rotebro) with { TrainDestination = Rotebro }, IsArrival: false, StationSignature: "Gdö");

        Assert.AreEqual(Rotebro, item.Terminus);
        Assert.IsNull(item.Via);
    }

    [TestMethod]
    public void WithoutWhereItRuns_TheNeighbourIsShown()
    {
        var item = new TrainListItem(Section(otherEnd: null, neighbour: Spiten), IsArrival: false, StationSignature: "Rse");

        Assert.AreEqual(Spiten, item.OtherEnd);
        Assert.IsNull(item.ClearedWith);
    }

    private static TrainSectionData Section(PlaceData? otherEnd, PlaceData neighbour) => new()
    {
        Id = 1,
        Train = "CN Kp5624",
        TrainState = "Planned",
        State = "None",
        From = "Rse",
        To = otherEnd?.Signature ?? neighbour.Signature,
        DepartureTrack = "1",
        ArrivalTrack = "1",
        ScheduledDeparture = "09:54",
        ScheduledArrival = "09:59",
        CurrentTrackStretch = 0,
        TotalTrackStretches = 1,
        Actions = [],
        FromPlace = Rise,
        ToPlace = otherEnd,
        Neighbour = neighbour,
    };
}
