using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

/// <summary>
/// Which trains a dispatcher is shown at a moment of operation, with the Värnamo plan, whose operating days have
/// different trains: every delayed train, and at most ten ahead, also across the day start in 24-hour operation.
/// </summary>
[TestClass]
public sealed class CurrentTrainsTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";
    private const int MaxAhead = 10;

    private Broker _broker = null!;
    private StationDispatcher _busiest = null!;

    public TestContext TestContext { get; set; } = null!;

    private TimeSpan DayStart => _broker.ScheduleStartTime;

    [TestInitialize]
    public async Task TestInitialize()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        _broker = new Broker(new TimetableBrokerDataProvider(plan), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        _busiest = _broker.GetDispatchers().OfType<StationDispatcher>().MaxBy(d => _broker.GetDeparturesFor(d, int.MaxValue).Count())!;
    }

    [TestMethod]
    public void APlanWithDifferentTrainsOnDifferentDays_DependsOnTheDay() =>
        Assert.IsTrue(_broker.DependsOnOperatingDay);

    [TestMethod]
    public void AClockWithoutDays_CannotDecideWhichTrainsToShow()
    {
        var now = _broker.OperatingTimeFrom(ClockTime.WithoutDay(TimeSpan.FromHours(8)));

        Assert.IsTrue(now.IsFail);
        Assert.AreEqual(OperatingTimeErrors.OperatingDayUnknown, now.Error);
    }

    [TestMethod]
    public void TheClocksDays_AreTheOperatingDay()
    {
        var now = _broker.OperatingTimeFrom(ClockTime.InSession(2, TimeSpan.FromHours(8)));

        Assert.AreEqual(new OperatingTime(2, TimeSpan.FromHours(8)), now.Value);
    }

    [TestMethod]
    public async Task AClocksWeekday_IsTheSessionCountedFromThePlansStartDay()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        plan.Timetable.Settings.General.StartDay = DayOfWeek.Friday;
        var broker = new Broker(new TimetableBrokerDataProvider(plan), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, TestContext.CancellationToken);

        var now = broker.OperatingTimeFrom(ClockTime.OnWeekday(DayOfWeek.Saturday, TimeSpan.FromHours(8)));

        Assert.AreEqual(DayOfWeek.Friday, broker.FirstSessionWeekday);
        Assert.AreEqual(new OperatingTime(2, TimeSpan.FromHours(8)), now.Value);
    }

    [TestMethod]
    public void TheTrains_AreEveryDelayedOneAndTenAheadInTotal()
    {
        var now = new OperatingTime(2, DayStart + TimeSpan.FromHours(3));
        var trains = _broker.GetCurrentTrainsFor(_busiest, now, MaxAhead);
        var allDepartures = _broker.GetDeparturesFor(_busiest, int.MaxValue).ToList();

        var delayedDepartures = trains.Departures.Where(d => d.IsDelayedDepartureAt(now, DayStart)).ToList();
        var ahead = trains.Departures.Where(d => !d.IsDelayedDepartureAt(now, DayStart))
            .Concat(trains.Arrivals.Where(a => !a.IsDelayedArrivalAt(now, DayStart)))
            .ToList();

        Assert.IsNotEmpty(delayedDepartures, "The trains of the operating day before 08:00 are not dispatched, so they are delayed.");
        Assert.HasCount(allDepartures.Count(d => d.IsDelayedDepartureAt(now, DayStart)), delayedDepartures);
        Assert.HasCount(MaxAhead, ahead, "Arrivals and departures ahead are counted together.");
    }

    [TestMethod]
    public void ByDirection_EachDirectionHasItsOwnTenAhead()
    {
        var now = new OperatingTime(2, DayStart + TimeSpan.FromHours(3));
        var directions = new StationDirections(_busiest.Station, _broker.TrainSections);
        var trains = _broker.GetCurrentTrainsFor(_busiest, now, MaxAhead, section => directions.DirectionOf(section)?.Signature);

        var aheadByDirection = trains.Departures.Where(d => !d.IsDelayedDepartureAt(now, DayStart))
            .Concat(trains.Arrivals.Where(a => !a.IsDelayedArrivalAt(now, DayStart)))
            .GroupBy(s => directions.DirectionOf(s)?.Signature)
            .ToList();

        Assert.IsGreaterThan(1, aheadByDirection.Count, "The station has more than one direction.");
        Assert.IsTrue(aheadByDirection.All(d => d.Count() <= MaxAhead));
        Assert.Contains(d => d.Count() == MaxAhead, aheadByDirection);
    }

    [TestMethod]
    public void AroundTheClock_TheTrainsAheadContinueIntoTheNextOperatingDay()
    {
        // The clock has passed midnight into day 2, just before the time of day operation started at on day 1.
        var now = OperatingTime.FromClock(clockDay: 2, DayStart - TimeSpan.FromMinutes(1), DayStart);
        var ahead = _broker.GetCurrentTrainsFor(_busiest, now, MaxAhead).Departures
            .Where(d => !d.IsDelayedDepartureAt(now, DayStart))
            .ToList();

        Assert.AreEqual(1, now.OperatingDay);
        Assert.Contains(d => d.Departure.Train.OperatingDay == 2, ahead, "The first trains of operating day 2 are ahead.");
        Assert.AreSequenceEqual(
            ahead.OrderBy(d => d.ScheduledDepartureInPeriod(DayStart)).ToList(), ahead, "The trains ahead are in the order of their time.");
    }

    [TestMethod]
    public void AroundTheClock_ATrainOfThePreviousDayStillWaitingIsDelayed()
    {
        var now = new OperatingTime(2, DayStart + TimeSpan.FromMinutes(30));
        var departures = _broker.GetCurrentTrainsFor(_busiest, now, MaxAhead).Departures;

        Assert.Contains(d => d.Departure.Train.OperatingDay == 1 && d.IsDelayedDepartureAt(now, DayStart), departures);
    }
}
