using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

/// <summary>
/// Where trains of the Värnamo plan are, and the track they use, as they are dispatched, on day 2.
/// </summary>
[TestClass]
public sealed class TrainPositionTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";
    private const int Day = 2;
    private static readonly TimeSpan ActiveAfterArrival = TimeSpan.FromMinutes(10);

    private Broker _broker = null!;
    private TimeSpan _now = TimeSpan.FromHours(6);

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task TestInitialize()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        _broker = new Broker(new TimetableBrokerDataProvider(plan), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ATrainPassingAJunctionWorkedFromAfar_IsBetweenTheStationAndTheJunction_AndThenBeyondIt()
    {
        var section = _broker.TrainSections.First(s =>
            s.Departure.Train.OperatingDay == Day && s.IsFirst && s.From.Signature == "Gdö" && s.To.Signature == "R" && s.Departure.Train.EarlierInDuty.Count == 0);
        Assert.IsEmpty(Positions(), "No train is active before it is manned.");

        await DoAsync(section, "Gdö", DispatchAction.AssignDriver);
        Assert.AreEqual("Gdö", WhereIs(section));
        await DoAsync(section, "Gdö", DispatchAction.Request);
        await DoAsync(section, "R", DispatchAction.Accept);
        Assert.AreEqual("Gdö", WhereIs(section));
        await DoAsync(section, "Gdö", DispatchAction.Depart);
        Assert.AreEqual("Gdö-Tby", WhereIs(section));
        await DoAsync(section, "Gdö", DispatchAction.Pass);
        Assert.AreEqual("Tby-R", WhereIs(section));
        await DoAsync(section, "R", DispatchAction.Arrive);
        Assert.AreEqual("R", WhereIs(section));
    }

    [TestMethod]
    public async Task ATrainPassingPlacesWithoutDispatcher_IsBetweenTheMarkedPlaces_ByWayOfThem()
    {
        // 3133 Göteborg → Ebbehøj → Rytterhagen → Holmlid → Tjärby → Gårdsjö: the industrial areas are marked by no one.
        var sections = SectionsOf(3133);
        await DoAsync(sections[0], "Gbg", DispatchAction.AssignDriver);
        await RunAsync(sections[0], "Gbg", "Ebh");
        await DoAsync(sections[1], "Ebh", DispatchAction.Request);
        await DoAsync(sections[1], "Gdö", DispatchAction.Accept);
        await DoAsync(sections[1], "Ebh", DispatchAction.Depart);

        var between = (TrainBetweenPlaces)Positions().Single();

        Assert.AreEqual("Ebh,Ryt,Hld,Tby", string.Join(',', between.Route.Select(p => p.Signature)));
    }

    [TestMethod]
    public async Task ATrainAtAPlace_GoesNextToTheFirstPlaceAhead_ButNotAtTheEnd()
    {
        // 3133 Göteborg → (Hgt) → Ebbehøj → (Rytterhagen, Holmlid, Tjärby) → Gårdsjö.
        var sections = SectionsOf(3133);
        await DoAsync(sections[0], "Gbg", DispatchAction.AssignDriver);
        Assert.AreEqual("Hgt", ((TrainAtPlace)Positions().Single()).Next?.Signature);

        await RunAsync(sections[0], "Gbg", "Ebh");
        var atEbbehoj = (TrainAtPlace)Positions().Single();
        Assert.AreEqual(("Ebh", "Ryt"), (atEbbehoj.Place.Signature, atEbbehoj.Next?.Signature));

        foreach (var section in sections.Skip(1))
        {
            await DoAsync(section, section.RequestingDispatcher!.Signature, DispatchAction.Request);
            await DoAsync(section, section.AcceptingDispatcher!.Signature, DispatchAction.Accept);
            await DoAsync(section, section.DepartingDispatcher!.Signature, DispatchAction.Depart);
            while (!section.IsOnLastTrackStretch)
                await DoAsync(section, ((SignalControlledPlace)section.NextControlPoint!).ControlledBy!.Signature, DispatchAction.Pass);
            await DoAsync(section, section.ArrivingDispatcher!.Signature, DispatchAction.Arrive);
        }
        Assert.IsNull(((TrainAtPlace)Positions().Single()).Next, "Not on its way at its final destination.");
    }

    // The tracks of Gårdsjö, Tjärby (a junction worked from Gårdsjö) and Rotebro, and the line between them.
    [TestMethod]
    public async Task TheTrackATrainUses_IsClearedWhenAccepted_OccupiedWhereItIs_AndReleasedBehindIt()
    {
        var section = _broker.TrainSections.First(s =>
            s.Departure.Train.OperatingDay == Day && s.IsFirst && s.From.Signature == "Gdö" && s.To.Signature == "R" && s.Departure.Train.EarlierInDuty.Count == 0);
        Assert.AreEqual("", Uses());

        await DoAsync(section, "Gdö", DispatchAction.AssignDriver);
        Assert.AreEqual("Gdö!", Uses());
        await DoAsync(section, "Gdö", DispatchAction.Request);
        Assert.AreEqual("Gdö!", Uses());
        await DoAsync(section, "R", DispatchAction.Accept);
        Assert.AreEqual("Gdö! Gdö-Tby R Tby Tby-R", Uses());
        await DoAsync(section, "Gdö", DispatchAction.Depart);
        Assert.AreEqual("Gdö-Tby! R Tby Tby-R", Uses());
        await DoAsync(section, "Gdö", DispatchAction.Pass);
        Assert.AreEqual("R Tby-R!", Uses());
        await DoAsync(section, "R", DispatchAction.Arrive);
        Assert.AreEqual("R!", Uses());
        Assert.AreEqual(section.Arrival.Track, _broker.TrackUsesAt(Now, ActiveAfterArrival).OfType<StationTrackUse>().Single().Track);
    }

    [TestMethod]
    public async Task TracksAtPlacesNoDispatcherMarks_FollowTheLineThroughThem()
    {
        // 3133 Göteborg → Ebbehøj → (Rytterhagen, Holmlid: industrial areas) → Tjärby → Gårdsjö.
        var sections = SectionsOf(3133);
        await DoAsync(sections[0], "Gbg", DispatchAction.AssignDriver);
        await RunAsync(sections[0], "Gbg", "Ebh");
        await DoAsync(sections[1], "Ebh", DispatchAction.Request);
        await DoAsync(sections[1], "Gdö", DispatchAction.Accept);
        Assert.AreEqual("Ebh! Ebh-Ryt Gdö Hld Hld-Tby Ryt Ryt-Hld Tby Tby-Gdö", Uses());

        await DoAsync(sections[1], "Ebh", DispatchAction.Depart);
        Assert.AreEqual("Ebh-Ryt! Gdö Hld! Hld-Tby! Ryt! Ryt-Hld! Tby Tby-Gdö", Uses());

        await DoAsync(sections[1], "Ebh", DispatchAction.Abort);
        Assert.AreEqual("Ebh-Ryt! Hld! Hld-Tby! Ryt! Ryt-Hld!", Uses(), "Canceled on the line, only where it is.");
        await DoAsync(sections[1], "Ebh", DispatchAction.Clear);
        Assert.AreEqual("", Uses());
    }

    [TestMethod]
    public async Task ARevokedDeparture_IsNoLongerClearedButTheTrainStands()
    {
        var section = SectionsOf(3133)[0];
        await DoAsync(section, "Gbg", DispatchAction.AssignDriver);
        await DoAsync(section, "Gbg", DispatchAction.Request);
        await DoAsync(section, "Ebh", DispatchAction.Accept);
        await DoAsync(section, "Gbg", DispatchAction.Revoke);

        Assert.AreEqual("Gbg!", Uses());
    }

    [TestMethod]
    public async Task ATrainAtItsFinalDestination_IsActiveForAWhile_AndItsReturnTrainFollows()
    {
        // 5624 Rise → Tremetsrud, and 5625 back with the same duty: manned with 5624, but its driver is on that train.
        var section = SectionsOf(5624).Single();
        var back = SectionsOf(5625).Single();
        _now = section.Departure.Scheduled.DepartureTime.TimeOfDay;
        await DoAsync(section, "Rse", DispatchAction.AssignDriver);
        Assert.AreEqual(TrainState.Manned, back.Departure.Train.EffectiveState);
        Assert.IsNull(WhereIs(back));
        await DoAsync(section, "Rse", DispatchAction.Request);
        await DoAsync(section, "Spn", DispatchAction.Accept);
        await DoAsync(section, "Rse", DispatchAction.Depart);
        Assert.AreEqual("Rse-Tre", WhereIs(section));
        await DoAsync(section, "Rse", DispatchAction.Arrive);

        Assert.AreEqual("Tre", WhereIs(section));
        var ended = Positions().OfType<TrainAtPlace>().Single(at => at.Train.Id == section.Departure.Train.Id);
        Assert.AreEqual((null, "Rse"), (ended.Next, ended.Previous?.Signature));
        Assert.AreEqual("Tre", WhereIs(back));
        _now += ActiveAfterArrival;
        Assert.AreEqual("Tre", WhereIs(section));
        _now += TimeSpan.FromMinutes(1);
        Assert.IsNull(WhereIs(section));
        Assert.AreEqual("Tre", WhereIs(back), "It is manned until it runs.");
    }

    [TestMethod]
    public async Task ATrainWhoseArrivalNoOneMarks_IsTakenToArriveAsLateAsItDeparted()
    {
        // 4126 Nättelund → Mohult → Sura by: the branch to Sura by is done for Mohult when the train departs.
        var sections = SectionsOf(4126);
        var branch = sections[1];
        var late = TimeSpan.FromMinutes(5);
        var runningTime = branch.Arrival.Scheduled.ArrivalTime - branch.Departure.Scheduled.DepartureTime;
        _now = branch.Departure.Scheduled.DepartureTime.TimeOfDay + late;
        await DoAsync(sections[0], "Nlu", DispatchAction.AssignDriver);
        await RunAsync(sections[0], "Nlu", "Mot");
        await DoAsync(branch, "Mot", DispatchAction.Depart);

        Assert.AreEqual("Mot-Sub", WhereIs(branch));
        Assert.AreEqual(late, Positions().Single().Delay);
        _now += runningTime;
        Assert.AreEqual("Sub", WhereIs(branch));
        _now += ActiveAfterArrival + TimeSpan.FromMinutes(1);
        Assert.IsNull(WhereIs(branch));
    }

    // L 406 Steinsnes → Triangeln → Tveiten: beyond the junction Triangeln no one marks it. L 407 returns with the same duty.
    [TestMethod]
    public async Task ATrainBeyondThePlacesItIsDispatchedAt_RunsAsScheduled_AsLateAsItDeparted()
    {
        var section = SectionsOf(406).Single();
        var back = SectionsOf(407)[0];
        var beyond = section.Departure.Train.RunAfterDispatch.Single();
        var before = back.Departure.Train.RunBeforeDispatch.Single();
        var late = TimeSpan.FromMinutes(5);
        _now = section.Departure.Scheduled.DepartureTime.TimeOfDay + late;
        await DoAsync(section, "Ste", DispatchAction.AssignDriver);
        await DoAsync(section, "Ste", DispatchAction.Depart);
        Assert.AreEqual("Ste-Tri", WhereIs(section));

        _now = beyond.Departure.TimeOfDay + late;
        Assert.AreEqual("Tri-Tve", WhereIs(section));
        Assert.AreEqual(late, Positions().Single().Delay);
        Assert.AreEqual("Tri-Tve!", Uses());
        _now = beyond.Arrival.TimeOfDay + late;
        Assert.AreEqual("Tve", WhereIs(section));
        Assert.AreEqual("Tve", WhereIs(back));

        _now = before.Departure.TimeOfDay;
        Assert.AreEqual("Tve-Tri", WhereIs(back));
        _now = before.Arrival.TimeOfDay;
        Assert.AreEqual("Tri", WhereIs(back), "It waits there for the go.");
    }

    [TestMethod]
    public async Task ACanceledTrain_IsActiveOnlyUntilItIsClearedFromTheLine()
    {
        var sections = SectionsOf(3133);
        await DoAsync(sections[0], "Gbg", DispatchAction.AssignDriver);
        await DoAsync(sections[0], "Gbg", DispatchAction.Cancel);
        Assert.IsEmpty(Positions());

        await DoAsync(sections[0], "Gbg", DispatchAction.UndoTrainState);
        await RunAsync(sections[0], "Gbg", "Ebh");
        await DoAsync(sections[1], "Ebh", DispatchAction.Request);
        await DoAsync(sections[1], "Gdö", DispatchAction.Accept);
        await DoAsync(sections[1], "Ebh", DispatchAction.Depart);
        await DoAsync(sections[1], "Ebh", DispatchAction.Abort);
        Assert.AreEqual("Ebh-Tby", WhereIs(sections[1]));
        await DoAsync(sections[1], "Ebh", DispatchAction.Clear);
        Assert.IsEmpty(Positions());
    }

    [TestMethod]
    public async Task ATrainFromAStationByPhone_IsActiveWhenItLeaves()
    {
        var section = _broker.TrainSections.First(s =>
            s.Departure.Train.OperatingDay == Day && s.IsFirst && s.From.Signature == "Gdö" && s.To.Signature == "R");
        await _broker.SetDispatchedByPhoneAsync(Dispatcher("Gdö").Id, true, TestContext.CancellationToken);
        Assert.AreEqual(TrainState.Manned, section.Departure.Train.EffectiveState);
        Assert.IsEmpty(Positions());

        await DoAsync(section, "R", DispatchAction.Accept);

        Assert.AreEqual("Gdö-Tby", WhereIs(section));
    }

    [TestMethod]
    public async Task WithoutAClockTime_ATrainIsActiveUntilItHasArrived()
    {
        var section = SectionsOf(5624).Single();
        await DoAsync(section, "Rse", DispatchAction.AssignDriver);
        Assert.ContainsSingle(_broker.TrainPositionsAt(null, ActiveAfterArrival));

        await DoAsync(section, "Rse", DispatchAction.Request);
        await DoAsync(section, "Spn", DispatchAction.Accept);
        await DoAsync(section, "Rse", DispatchAction.Depart);
        await DoAsync(section, "Rse", DispatchAction.Arrive);

        Assert.DoesNotContain(p => p.Train.Id == section.Departure.Train.Id, _broker.TrainPositionsAt(null, ActiveAfterArrival));
    }

    private OperatingTime Now => new(Day, _now);

    private IReadOnlyList<TrainPosition> Positions() => _broker.TrainPositionsAt(Now, ActiveAfterArrival);

    // What is used, occupied with a "!" when anything is: places, and lines as from-to.
    private string Uses() => string.Join(' ', _broker.TrackUsesAt(Now, ActiveAfterArrival)
        .GroupBy(use => use switch
        {
            StationTrackUse at => at.Place.Signature,
            LineTrackUse line => $"{line.From.Signature}-{line.To.Signature}",
        })
        .Select(uses => $"{uses.Key}{(uses.Any(use => use.IsOccupied) ? "!" : "")}")
        .Order(StringComparer.Ordinal));

    private string? WhereIs(TrainSection section) =>
        Positions().SingleOrDefault(p => p.Train.Id == section.Departure.Train.Id) switch
        {
            TrainAtPlace at => at.Place.Signature,
            TrainBetweenPlaces between => $"{between.From.Signature}-{between.To.Signature}",
            null => null,
        };

    private List<TrainSection> SectionsOf(int trainNumber) =>
        [.. _broker.TrainSections
            .Where(s => s.Departure.Train.Identity.Number == trainNumber && s.Departure.Train.OperatingDay == Day)
            .OrderBy(s => s.Departure.SequenceNumber)];

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);

    private async Task RunAsync(TrainSection section, string from, string to)
    {
        await DoAsync(section, from, DispatchAction.Request);
        await DoAsync(section, to, DispatchAction.Accept);
        await DoAsync(section, from, DispatchAction.Depart);
        await DoAsync(section, to, DispatchAction.Arrive);
    }

    private async Task DoAsync(TrainSection section, string signature, DispatchAction action)
    {
        var context = _broker.GetActionsFor(section, Dispatcher(signature)).Single(a => a.Action == action);
        var result = await _broker.ExecuteAsync(context, Now, TestContext.CancellationToken);
        Assert.IsTrue(result.HasValue, result.Error);
    }
}

file static class TimeSpanExtensions
{
    extension(TimeSpan time)
    {
        // Scheduled times are within the whole period of operating days.
        public TimeSpan TimeOfDay => time - TimeSpan.FromDays(time.Days);
    }
}
