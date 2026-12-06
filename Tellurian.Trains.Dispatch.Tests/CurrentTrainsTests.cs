using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;

namespace Tellurian.Trains.Dispatch.Tests;

/// <summary>
/// Which trains a dispatcher is shown at a moment of operation, with the junction test case (one operating day):
/// train 201 departs A at 10:00, train 202 arrives at A at 10:04.
/// </summary>
[TestClass]
public sealed class CurrentTrainsTests
{
    private static readonly TimeSpan Ten = TimeSpan.FromHours(10);

    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task Setup()
    {
        _broker = new Broker(new JunctionTestDataProvider(), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
    }

    [TestMethod]
    public void APlanWithOneOperatingDay_DoesNotDependOnTheDay() =>
        Assert.IsFalse(_broker.DependsOnOperatingDay);

    [TestMethod]
    public void AClockWithoutTime_DecidesNoMoment()
    {
        var now = _broker.OperatingTimeFrom(clockTime: null);

        Assert.IsTrue(now.IsFail);
        Assert.AreEqual(OperatingTimeErrors.ClockTimeUnknown, now.Error);
    }

    [TestMethod]
    public void AClockWithoutDays_IsEnoughWhenEveryDayHasTheSameTrains()
    {
        var now = _broker.OperatingTimeFrom(ClockTime.WithoutDay(Ten));

        Assert.AreEqual(new OperatingTime(1, Ten), now.Value);
    }

    [TestMethod]
    public void AClocksDay_IsUsed()
    {
        var now = _broker.OperatingTimeFrom(ClockTime.InSession(1, Ten));

        Assert.AreEqual(new OperatingTime(1, Ten), now.Value);
    }

    [TestMethod]
    [DataRow(DayOfWeek.Monday, 1)]
    [DataRow(DayOfWeek.Wednesday, 3)]
    [DataRow(DayOfWeek.Sunday, 7)]
    public void AClocksWeekday_IsTheSessionCountedFromTheFirstSessionsWeekday(DayOfWeek weekday, int session)
    {
        var now = _broker.OperatingTimeFrom(ClockTime.OnWeekday(weekday, Ten));

        Assert.AreEqual(new OperatingTime(session, Ten), now.Value);
    }

    [TestMethod]
    [DataRow(DayOfWeek.Friday, 1)]
    [DataRow(DayOfWeek.Sunday, 3)]
    [DataRow(DayOfWeek.Monday, 4)]
    [DataRow(DayOfWeek.Thursday, 7)]
    public async Task AClocksWeekday_FollowsTheWeekOfAPlanStartingOnAnotherDay(DayOfWeek weekday, int session)
    {
        var broker = new Broker(new JunctionTestDataProvider { FirstSessionWeekday = DayOfWeek.Friday }, new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, TestContext.CancellationToken);

        var now = broker.OperatingTimeFrom(ClockTime.OnWeekday(weekday, Ten));

        Assert.AreEqual(new OperatingTime(session, Ten), now.Value);
    }

    [TestMethod]
    public void BeforeItsTime_ATrainIsAhead()
    {
        var now = new OperatingTime(1, TimeSpan.FromHours(9));
        var departure = _broker.GetCurrentTrainsFor(Dispatcher("A"), now, maxAhead: 10).Departures.Single();

        Assert.AreEqual(201, departure.Departure.Train.Identity.Number);
        Assert.IsFalse(departure.IsDelayedDepartureAt(now, _broker.ScheduleStartTime));
    }

    [TestMethod]
    public void AfterItsTime_ATrainNotYetDispatchedIsDelayed()
    {
        var now = new OperatingTime(1, Ten + TimeSpan.FromMinutes(10));
        var departure = _broker.GetCurrentTrainsFor(Dispatcher("A"), now, maxAhead: 10).Departures.Single();

        Assert.AreEqual(201, departure.Departure.Train.Identity.Number);
        Assert.IsTrue(departure.IsDelayedDepartureAt(now, _broker.ScheduleStartTime));
    }

    [TestMethod]
    public void ACanceledTrain_IsNotDelayed()
    {
        var dispatcher = Dispatcher("A");
        var section = _broker.GetDeparturesFor(dispatcher, 10).Single();
        Assert.IsTrue(_broker.GetActionsFor(section, dispatcher).Single(a => a.Action == DispatchAction.Cancel).Execute().HasValue);

        var now = new OperatingTime(1, Ten + TimeSpan.FromMinutes(10));

        Assert.IsEmpty(_broker.GetCurrentTrainsFor(dispatcher, now, maxAhead: 10).Departures);
    }

    [TestMethod]
    public void TheTrainsAhead_AreCountedTogetherInAPane()
    {
        // At A, train 201 departs at 10:00 and train 202 arrives at 10:04: the next train is 201.
        var trains = _broker.GetCurrentTrainsFor(Dispatcher("A"), new OperatingTime(1, TimeSpan.FromHours(9)), maxAhead: 1);

        Assert.AreEqual(201, trains.Departures.Single().Departure.Train.Identity.Number);
        Assert.IsEmpty(trains.Arrivals);
    }

    [TestMethod]
    public void EachPane_HasItsOwnTrainsAhead()
    {
        // By neighbour, train 201 to C and train 202 from D are in panes of their own.
        var a = (StationDispatcher)Dispatcher("A");
        var trains = _broker.GetCurrentTrainsFor(a, new OperatingTime(1, TimeSpan.FromHours(9)), maxAhead: 1, section => section.NeighbourOf(a.Station)?.Signature);

        Assert.HasCount(1, trains.Departures);
        Assert.HasCount(1, trains.Arrivals);
    }

    [TestMethod]
    public void WithoutTheTime_TheFirstTrainsAreShownAndNoneDelayed()
    {
        var trains = _broker.GetCurrentTrainsFor(Dispatcher("A"), now: null, maxAhead: 1);

        Assert.AreEqual(201, trains.Departures.Single().Departure.Train.Identity.Number);
        Assert.IsEmpty(trains.Arrivals);
    }

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);
}
