using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

/// <summary>
/// How a station's trains are grouped by direction and by neighbouring dispatcher, with the junction test case:
/// A–B–C and D–B–A, where B is a junction controlled by A.
/// </summary>
[TestClass]
public sealed class StationDirectionsTests
{
    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task Setup()
    {
        _broker = new Broker(new JunctionTestDataProvider(), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
    }

    [TestMethod]
    public void TrainsToAndFromDifferentDispatchersOverASharedStretch_RunInTheSameDirection()
    {
        var a = Station("A");
        var directions = new StationDirections(a, _broker.TrainSections);

        Assert.AreEqual("B", directions.DirectionOf(Section(201))!.Signature, "A → C runs over the junction B.");
        Assert.AreEqual("B", directions.DirectionOf(Section(202))!.Signature, "D → A runs over the junction B.");
    }

    [TestMethod]
    public void TrainsOverASharedStretch_HaveTheirOwnNeighbours()
    {
        var a = Station("A");

        Assert.AreEqual("C", Section(201).NeighbourOf(a)!.Signature);
        Assert.AreEqual("D", Section(202).NeighbourOf(a)!.Signature);
    }

    [TestMethod]
    public void AtTheOtherEnd_TheDirectionIsThePlaceNextToThatStation()
    {
        var c = Station("C");
        var directions = new StationDirections(c, _broker.TrainSections);

        Assert.AreEqual("B", directions.DirectionOf(Section(201))!.Signature);
        Assert.AreEqual("A", Section(201).NeighbourOf(c)!.Signature);
    }

    [TestMethod]
    public void AStationWithNoPartInASection_HasNoDirectionOrNeighbourForIt()
    {
        var d = Station("D");
        var directions = new StationDirections(d, _broker.TrainSections);

        Assert.IsNull(directions.DirectionOf(Section(201)));
        Assert.IsNull(Section(201).NeighbourOf(d));
    }

    [TestMethod]
    public void StationDispatcher_ListsItsArrivalsAndDepartures()
    {
        var dispatcher = (StationDispatcher)Station("A").Dispatcher;

        Assert.AreEqual(201, dispatcher.GetDepartures().Single().Departure.Train.Identity.Number);
        Assert.AreEqual(202, dispatcher.GetArrivals().Single().Departure.Train.Identity.Number);
    }

    [TestMethod]
    public void ASectionWithoutActionsForTheDispatcher_IsStillAmongItsArrivals()
    {
        // Before the train is requested, the arriving dispatcher A has no dispatch action for D → A,
        // but the train is still one of A's arrivals.
        var dispatcher = Station("A").Dispatcher;
        var section = Section(202);

        Assert.DoesNotContain(a => a.IsDispatchAction, _broker.GetActionsFor(section, dispatcher));
        Assert.Contains(section, _broker.GetArrivalsFor(dispatcher, 10).ToList());
    }

    private Station Station(string signature) =>
        ((StationDispatcher)_broker.GetDispatchers().Single(d => d.Signature == signature)).Station;

    private TrainSection Section(int trainNumber) =>
        _broker.TrainSections.Single(s => s.Departure.Train.Identity.Number == trainNumber);
}
