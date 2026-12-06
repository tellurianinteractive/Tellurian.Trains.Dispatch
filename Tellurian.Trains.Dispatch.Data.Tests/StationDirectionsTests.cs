using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

/// <summary>
/// The directions of trains at a station, with trains from the Värnamo plan that start, end or leave the line away
/// from manned stations. Day 2 is used, since day 1 excludes trains whose duty starts before 05:00.
/// </summary>
[TestClass]
public sealed class StationDirectionsTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";
    private const int Day = 2;

    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task TestInitialize()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        _broker = new Broker(new TimetableBrokerDataProvider(plan), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
    }

    [TestMethod]
    public void TrainEndingAlongTheLine_RunsInTheDirectionOfTheDispatcherItComesFrom()
    {
        // Kp 5624 Rise → Tremetsrud ends before Spiten, but Spiten has it among its arrivals: it runs in the
        // direction of Rise at Spiten, as the trains between Rise and Spiten do.
        var spiten = Station("Spn");
        var leaving = SectionsOf(5624).Single();
        var directions = new StationDirections(spiten, _broker.TrainSections);
        var betweenRiseAndSpiten = _broker.TrainSections.First(s =>
            s.Kind == TrainSectionKind.Normal && s.TrackStretches.Count > 0 &&
            s.NeighbourOf(spiten)?.Signature == "Rse");

        Assert.IsNull(leaving.PlaceNextTo(spiten), "The train never comes to Spiten.");
        Assert.AreEqual("Rse", leaving.NeighbourOf(spiten)!.Signature);
        Assert.AreEqual(directions.DirectionOf(betweenRiseAndSpiten), directions.DirectionOf(leaving));
    }

    [TestMethod]
    public void TrainTowardsADriverWorkedEnd_HasThatEndAsNeighbour()
    {
        // L 406 Steinsnes → Steinsnes vest → Triangeln: Triangeln has no dispatcher, so it is the neighbour itself,
        // and the train runs in the direction of Steinsnes vest, the junction next to Steinsnes.
        var steinsnes = Station("Ste");
        var section = SectionsOf(406).Single();
        var directions = new StationDirections(steinsnes, _broker.TrainSections);

        Assert.AreEqual("Tri", section.NeighbourOf(steinsnes)!.Signature);
        Assert.AreEqual(section.Places[1], directions.DirectionOf(section));
        Assert.AreNotEqual("Tri", directions.DirectionOf(section)!.Signature);
    }

    private Station Station(string signature) =>
        ((StationDispatcher)_broker.GetDispatchers().Single(d => d.Signature == signature)).Station;

    private List<TrainSection> SectionsOf(int trainNumber) =>
        [.. _broker.TrainSections
            .Where(s => s.Departure.Train.Identity.Number == trainNumber && s.Departure.Train.OperatingDay == Day)
            .OrderBy(s => s.Departure.SequenceNumber)];
}
