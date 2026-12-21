using Microsoft.Extensions.DependencyInjection;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Register;
using Tellurian.Trains.Dispatch.Server.Simulation;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The simulated dispatchers, running through a day of the Värnamo plan minute by minute.
[TestClass]
public sealed class SimulatorTests
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task OnTime_EveryTrainOfTheDay_RunsToTheEnd_AsScheduled()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0 });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        var trains = TrainsOf(broker, operatingDay: 1);
        Assert.IsNotEmpty(trains);
        Assert.AreEqual(string.Empty, string.Join("\n", trains.Where(train => !HasEnded(broker, train)).Select(Describe).Take(25)), "Trains not completed.");
        var departures = DepartedSections(broker, operatingDay: 1).ToList();
        Assert.IsTrue(departures.Count(s => s.Departure.DepartedAt <= s.ScheduledDepartureInPeriod(broker.ScheduleStartTime) + Minute) > departures.Count * 9 / 10,
            "Almost every train departs on time, waiting only for the line.");
    }

    [TestMethod]
    public async Task WithDelays_EveryTrainOfTheDay_RunsToTheEnd_SomeLate()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0.5, MaxDelayMinutes = 10, Seed = 7 });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        Assert.AreEqual(string.Empty, string.Join("\n", TrainsOf(broker, operatingDay: 1).Where(train => !HasEnded(broker, train)).Select(Describe).Take(25)), "Trains not completed.");
        var dayStart = broker.ScheduleStartTime;
        Assert.IsTrue(DepartedSections(broker, operatingDay: 1).Any(s => s.Departure.DepartedAt > s.ScheduledDepartureInPeriod(dayStart) + 2 * Minute),
"Some trains are late.");
    }

    [TestMethod]
    public async Task FreightTrains_MayDepartEarly_PassengerTrainsNever()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0.3, FreightEarlyChance = 0.5, Seed = 11 });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        var dayStart = broker.ScheduleStartTime;
        var early = DepartedSections(broker, operatingDay: 1).Where(s => s.Departure.DepartedAt < s.ScheduledDepartureInPeriod(dayStart)).ToList();
        Assert.IsNotEmpty(early, "Some freight trains depart early.");
        Assert.IsTrue(early.All(s => s.Departure.Train.IsFreight), "Only freight trains depart early.");
        Assert.IsTrue(early.All(s => s.Departure.DepartedAt >= s.ScheduledDepartureInPeriod(dayStart) - TimeSpan.FromMinutes(new SimulatorSettings().FreightMaxEarlyMinutes)),
            "No more than the most they may.");
        Assert.AreEqual(string.Empty, string.Join("\n", TrainsOf(broker, operatingDay: 1).Where(train => !HasEnded(broker, train)).Select(Describe).Take(25)), "Trains not completed.");
    }

    [TestMethod]
    public async Task TrainsTake_TwoMinutesAtAStationForPassengers_AndOtherwiseOne_AlsoPassing()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0.3, Seed = 5 });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        var calls = DepartedSections(broker, operatingDay: 1)
            .Select(s => s.Departure).Where(call => call.ArrivedAt is not null)
            .ToLookup(call => call.IsPassengerStop);
        var (forPassengers, others) = (calls[true], calls[false]);
        Assert.IsNotEmpty(forPassengers);
        Assert.IsNotEmpty(others);
        Assert.IsTrue(forPassengers.All(call => !call.Train.IsFreight));
        Assert.DoesNotContain(call => call.DepartedAt - call.ArrivedAt < 2 * Minute, forPassengers, "Passengers have two minutes to get on and off.");
        Assert.DoesNotContain(call => call.DepartedAt - call.ArrivedAt < Minute, others);
    }

    // The trains of day 2 before 05:00, when day 1 started, run in the night after day 1.
    [TestMethod]
    public async Task TheNightAfterDay1_HasTheNightTrainsOfDay2()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0, FreightEarlyChance = 0 });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        var dayStart = broker.ScheduleStartTime;
        var ofTheNight = TrainsOf(broker, operatingDay: 2)
            .Where(train => broker.TrainSections.Where(s => s.Departure.Train.Id == train.Id).All(s => s.ScheduledArrivalInPeriod(dayStart) < TimeSpan.FromDays(1) + dayStart))
            .ToList();
        Assert.IsGreaterThan(20, ofTheNight.Count);
        Assert.AreEqual(string.Empty, string.Join("\n", ofTheNight.Where(train => !HasEnded(broker, train)).Select(Describe)), "Trains not completed.");
    }

    [TestMethod]
    public async Task AStationLeftToPeople_IsNotDispatched_AndTrainsWaitForIt()
    {
        await using var server = await StartedServerAsync();
        var broker = server.Services.GetRequiredService<IBroker>();
        var people = broker.GetDispatchers().First(d => d.Signature == "Spn");
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0, StationsLeftToPeople = [people.Signature] });

        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        Assert.IsEmpty(broker.Register.OfType<TrainActionEntry>().Where(entry => entry.DispatcherId == people.Id), "Nothing done for the station left to people.");
        Assert.IsTrue(TrainsOf(broker, operatingDay: 1).Any(train => HasEnded(broker, train)), "The other stations dispatch.");
        Assert.IsTrue(broker.TrainSections.Any(s => s.Departure.Train.OperatingDay == 1 && s.State == DispatchState.Requested && s.AcceptingDispatcher?.Id == people.Id),
            "Trains requested to the station wait for it to accept them.");
    }

    [TestMethod]
    public async Task WhenAPersonProposesIt_SimulatedStationsAccept_AndTrainsRunTheDayWithoutRequests()
    {
        await using var server = new DispatchServer(settings: new Dictionary<string, string?> { ["Dispatching:AllowDepartureWithoutRequest"] = "true" });
        _ = await server.GetDispatchersAsync(Cancellation);
        var broker = server.Services.GetRequiredService<IBroker>();
        var munkerod = broker.GetDispatchers().Single(d => d.Signature == "Mkd");
        var fullerup = broker.GetDispatchers().Single(d => d.Signature == "Ful");
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0.3, Seed = 5 });
        var start = new OperatingTime(1, broker.ScheduleStartTime);
        Assert.IsTrue((await broker.ExecuteAsync(LineAgreementAction.Propose, munkerod, fullerup.Id, start, Cancellation)).HasValue);

        var accepted = (await simulator.AcceptProposalsAsync(start, Cancellation)).Single();
        await SimulateDayAsync(broker, simulator, operatingDay: 1);

        Assert.AreEqual((fullerup.Id, munkerod.Id), (accepted.Station.Id, accepted.Neighbour.Id));
        Assert.AreEqual(string.Empty, string.Join("\n", TrainsOf(broker, operatingDay: 1).Where(train => !HasEnded(broker, train)).Select(Describe).Take(25)), "Trains not completed.");
        var between = broker.TrainSections.Where(broker.DepartsWithoutRequest).Select(s => s.Id).ToHashSet();
        var done = broker.Register.OfType<TrainActionEntry>().Where(entry => between.Contains(entry.SectionId)).Select(entry => entry.Action).ToHashSet();
        Assert.Contains(DispatchAction.Arrive, done);
        Assert.DoesNotContain(DispatchAction.Request, done);
        Assert.DoesNotContain(DispatchAction.Accept, done);
    }

    [TestMethod]
    public async Task TheSimulatorClock_RunsByItself_AndDispatches()
    {
        await using var server = new DispatchServer(settings: new Dictionary<string, string?>
        {
            ["Clock:Source"] = "Simulator",
            ["Simulator:Speed"] = "6000",
            ["Simulator:DelayChance"] = "0",
        });
        _ = await server.GetDispatchersAsync(Cancellation);
        var broker = server.Services.GetRequiredService<IBroker>();
        var clock = server.Services.GetRequiredService<IClock>();
        var start = clock.Reading.Time!.TimeOfDay;

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (broker.Register.Count == 0 && DateTime.UtcNow < deadline) await Task.Delay(100, Cancellation);

        while (clock.Reading.Time!.TimeOfDay <= start && DateTime.UtcNow < deadline) await Task.Delay(100, Cancellation);
        Assert.IsGreaterThan(start, clock.Reading.Time!.TimeOfDay, "The clock runs.");
        Assert.AreEqual(ClockState.Running, clock.Reading.State);
        Assert.IsNotEmpty(broker.Register, "Trains are dispatched.");
        Assert.IsNull(server.Services.GetService<ManualClock>(), "The simulator has a clock of its own.");
    }

    private async Task<DispatchServer> StartedServerAsync()
    {
        var server = new DispatchServer();
        _ = await server.GetDispatchersAsync(Cancellation);
        return server;
    }

    // Minute by minute through the operating day and into the next morning, for the trains still on their way;
    // checking at each minute that no trains meet on a single track.
    private async Task SimulateDayAsync(IBroker broker, DispatchSimulator simulator, int operatingDay)
    {
        _broker = broker;
        var dayStart = broker.ScheduleStartTime;
        for (var time = TimeSpan.Zero; time < TimeSpan.FromHours(26); time += Minute)
        {
            var day = time < TimeSpan.FromDays(1) ? operatingDay : operatingDay + 1;
            var now = new OperatingTime(day, TimeSpan.FromTicks((dayStart + time).Ticks % TimeSpan.TicksPerDay));
            await simulator.DispatchAsync(now, Cancellation);
            AssertNoTrainsMeetOnSingleTrack(broker, now);
            AssertOneTrainHasEachLineTrack(broker, now);
            AssertTracksHaveRoom(broker, now);
        }
    }

    // Between two stations without signals on the way, only one train each way is requested, accepted or on its way.
    private static void AssertOneTrainHasEachLineTrack(IBroker broker, OperatingTime now)
    {
        var claims = broker.TrainSections
            .Where(s => s.State is DispatchState.Requested or DispatchState.Accepted or DispatchState.Departed && s.TrackStretches.Count > 0 && !s.IntermediateControlPoints.Any())
            .GroupBy(s => (s.From.Id, s.To.Id));
        foreach (var claim in claims) Assert.HasCount(1, claim, $"At {now}: {string.Join(", ", claim)} have the same line track.");
    }

    // A station track has one train, or two when it is at least five metres. A train that has ended is the same as the one its
    // driver leaves with.
    private static void AssertTracksHaveRoom(IBroker broker, OperatingTime now)
    {
        var ended = broker.TrainPositionsAt(now, TimeSpan.Zero).OfType<TrainAtPlace>().Where(at => at.Next is null).Select(at => at.Train.Id).ToHashSet();
        foreach (var track in broker.TrackUsesAt(now, TimeSpan.Zero).OfType<StationTrackUse>().Where(use => use.Place is Station).GroupBy(use => (use.Place.Id, use.Track.Number)))
        {
            var trains = track.Select(use => use.Train).DistinctBy(train => train.Id).Where(train => !ended.Contains(train.Id)).ToList();
            Assert.IsLessThanOrEqualTo(track.First().Track.MaxLength >= 5 ? 2 : 1, trains.Count,
                $"At {now}: {string.Join(", ", trains.Select(t => t.Identity))} on track {track.Key.Number} at {track.First().Place.Signature}.");
        }
    }

    private static void AssertNoTrainsMeetOnSingleTrack(IBroker broker, OperatingTime now)
    {
        var departed = broker.TrainSections.Where(s => s.State == DispatchState.Departed && s.TrackStretches.Count > 0).ToList();
        foreach (var section in departed)
        {
            foreach (var other in departed.Where(o => o.Id > section.Id))
            {
                var meeting = Ahead(section).Intersect(Ahead(other))
                    .FirstOrDefault(stretch => stretch.Tracks.Count(t => !t.Direction.IsClosed) <= 1 && !Equals(EntryOf(section, stretch), EntryOf(other, stretch)));
                Assert.IsNull(meeting, $"At {now}: {section} and {other} meet on {meeting}.");
            }
        }
    }

    // Every section of the train is marked as arrived; nothing sets a train's state to Completed.
    private static bool HasEnded(IBroker broker, Train train) =>
        broker.TrainSections.Where(s => s.Departure.Train.Id == train.Id).All(s => s.State == DispatchState.Arrived || s.IsOnlyByPhone);

    // Where the train is stuck: its first section not done, and why.
    private string Describe(Train train)
    {
        var sections = _broker!.TrainSections.Where(s => s.Departure.Train.Id == train.Id).OrderBy(s => s.Id).ToList();
        var stuck = sections.FirstOrDefault(s => s.State != DispatchState.Arrived);
        return $"{train.Identity} {train.State}: {stuck} {stuck?.Kind} {stuck?.State} at {stuck?.Departure.Scheduled.DepartureTime}";
    }

    private IBroker? _broker;

    private static IEnumerable<TrackStretch> Ahead(TrainSection section) => section.TrackStretches.Skip(section.CurrentTrackStretchIndex);

    private static OperationPlace EntryOf(TrainSection section, TrackStretch stretch) =>
        section.Places[section.TrackStretches.ToList().IndexOf(stretch)];

    private static List<Train> TrainsOf(IBroker broker, int operatingDay) =>
        broker.TrainSections.Select(s => s.Departure.Train).Where(t => t.OperatingDay == operatingDay).Distinct().ToList();

    private static IEnumerable<TrainSection> DepartedSections(IBroker broker, int operatingDay) =>
        broker.TrainSections.Where(s => s.Departure.Train.OperatingDay == operatingDay && s.Departure.DepartedAt is not null);
}
