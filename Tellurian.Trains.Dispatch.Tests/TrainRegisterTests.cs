using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Register;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

// The train register: every action entered with its time, recorded before it is done, and replayed on a restart.
// Simple Test Case: train TR P101 departs A 10:00, arrives B 10:02, departs B 10:03, arrives C 10:06.
[TestClass]
public sealed class TrainRegisterTests
{
    private static readonly TimeSpan DayStart = TimeSpan.Zero;

    private SimpleTestDataProvider _data = null!;
    private InMemoryTrainRegisterProvider _register = null!;
    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestInitialize]
    public async Task Setup()
    {
        _data = new SimpleTestDataProvider();
        _register = new InMemoryTrainRegisterProvider();
        _broker = new Broker(_data, _register, NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, Cancellation);
    }

    [TestMethod]
    public async Task AnAction_IsEnteredInTheRegisterWithItsTime()
    {
        var at = At(9, 55);

        await DoAsync("A", DispatchAction.AssignDriver, at);

        var entry = (TrainActionEntry)_broker.Register.Single();
        Assert.AreEqual(DispatchAction.AssignDriver, entry.Action);
        Assert.AreEqual(at, entry.At);
        Assert.AreEqual(Dispatcher("A").Id, entry.DispatcherId);
        Assert.AreEqual(FirstSection.Id, entry.SectionId);
        Assert.AreEqual(1, entry.Sequence);
        Assert.HasCount(1, _register.Entries, "The entry is recorded.");
    }

    [TestMethod]
    public async Task AnActionThatCannotBeRecorded_IsNotDone()
    {
        var broker = new Broker(new SimpleTestDataProvider(), new FailingRegister(), NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, Cancellation);
        var dispatcher = broker.GetDispatchers().First(d => d.Signature == "A");
        var manned = broker.GetDepartureActionsFor(dispatcher, 10).First(a => a.Action == DispatchAction.AssignDriver);

        await Assert.ThrowsExactlyAsync<IOException>(() => broker.ExecuteAsync(manned, At(9, 55), Cancellation));

        Assert.AreEqual(TrainState.Planned, manned.Section.Departure.Train.State, "Nothing is done that a restart could not replay.");
        Assert.IsEmpty(broker.Register);
    }

    [TestMethod]
    public async Task Departure_GetsItsTime_AndTellsHowLateTheTrainIs()
    {
        await RunToDepartureFromAAsync(departedAt: At(10, 4));

        var section = FirstSection;
        Assert.AreEqual(At(10, 4).InPeriod(DayStart), section.Departure.DepartedAt);
        Assert.AreEqual(TimeSpan.FromMinutes(4), section.DepartureDelayAt(At(10, 5), DayStart));
        Assert.AreEqual(TimeSpan.FromMinutes(4), section.ArrivalDelayAt(At(10, 5), DayStart), "It is expected to arrive as late as it departed.");
    }

    [TestMethod]
    public async Task ArrivingLate_MakesTheNextDepartureLate_LessTheTimeToStand()
    {
        await RunToDepartureFromAAsync(departedAt: At(10, 4));
        await DoAsync("B", DispatchAction.Arrive, At(10, 7));

        var next = _broker.TrainSections.Single(s => s.Previous is not null);
        Assert.AreEqual(TimeSpan.FromMinutes(5), FirstSection.ArrivalDelayAt(At(10, 7), DayStart));
        Assert.AreEqual(TimeSpan.FromMinutes(4), next.DepartureDelayAt(At(10, 7), DayStart), "Arrived 10:07, it is to stand one minute: departs 10:07 at the earliest, 4 minutes late.");
    }

    [TestMethod]
    public void ATrainNotYetDeparted_IsLateByHowLongItsTimeHasPassed()
    {
        Assert.IsNull(FirstSection.DepartureDelayAt(At(9, 59), DayStart), "Not late before its time.");
        Assert.AreEqual(TimeSpan.FromMinutes(3), FirstSection.DepartureDelayAt(At(10, 3), DayStart));
        Assert.IsNull(FirstSection.DepartureDelayAt(null, DayStart), "Not known without the clock's time.");
    }

    [TestMethod]
    public async Task OnARestart_TheRegisterIsReplayed()
    {
        await RunToDepartureFromAAsync(departedAt: At(10, 4));
        await DoAsync("B", DispatchAction.Arrive, At(10, 7));

        var restarted = await RestartAsync();

        var first = restarted.TrainSections.Single(s => s.Previous is null);
        Assert.AreEqual(DispatchState.Arrived, first.State);
        Assert.AreEqual(TrainState.Running, first.Departure.Train.State);
        Assert.AreEqual(At(10, 4).InPeriod(DayStart), first.Departure.DepartedAt);
        Assert.AreEqual(At(10, 7).InPeriod(DayStart), first.Arrival.ArrivedAt);
        Assert.HasCount(5, restarted.Register);
    }

    [TestMethod]
    public async Task OnARestart_ACancelCanStillBeUndone()
    {
        await DoAsync("A", DispatchAction.Cancel, At(9, 50));

        var restarted = await RestartAsync();

        var dispatcher = restarted.GetDispatchers().First(d => d.Signature == "A");
        var undo = restarted.GetDepartureActionsFor(dispatcher, 10).FirstOrDefault(a => a.Action == DispatchAction.UndoTrainState);
        Assert.IsNotNull(undo, "The train's earlier state is replayed too.");
        Assert.IsTrue((await restarted.ExecuteAsync(undo, At(9, 52), Cancellation)).HasValue);
        Assert.AreEqual(TrainState.Planned, undo.Section.Departure.Train.State);
    }

    [TestMethod]
    public async Task OnARestart_AnEntryThatCannotBeDone_IsLeftOut()
    {
        await DoAsync("A", DispatchAction.AssignDriver, At(9, 55));
        await _register.RecordAsync(new TrainActionEntry
        {
            Sequence = 2,
            RecordedAt = DateTimeOffset.UtcNow,
            SectionId = -1,
            Action = DispatchAction.Request,
            DispatcherId = Dispatcher("A").Id,
        }, Cancellation);

        var restarted = await RestartAsync();

        Assert.HasCount(1, restarted.Register);
        Assert.AreEqual(TrainState.Manned, restarted.TrainSections.First().Departure.Train.State);
    }

    [TestMethod]
    public async Task AStationSetByPhone_IsEnteredAndReplayed()
    {
        await _broker.SetDispatchedByPhoneAsync(Dispatcher("B").Id, true, At(9, 30), Cancellation);

        var restarted = await RestartAsync();

        var entry = (DispatchedByPhoneEntry)restarted.Register.Single();
        Assert.AreEqual(Dispatcher("B").Id, entry.StationId);
        Assert.IsTrue(restarted.GetDispatchers().OfType<StationDispatcher>().Single(d => d.Signature == "B").Station.IsDispatchedByPhone);
    }

    // Station A has tracks 1 and 2, station B only one.
    [TestMethod]
    public async Task AChangedTrack_IsEnteredAndReplayed_UntilTheTrainHasDeparted()
    {
        var track2 = FirstSection.From.Tracks[1];
        Assert.IsNull(FirstSection.ArrivalTrackDispatcher, "There is no other track at B.");
        Assert.IsFalse((await _broker.ChangeTrackAsync(FirstSection, true, track2, Dispatcher("B"), At(9, 50), Cancellation)).HasValue, "Only by the station's own dispatcher.");

        Assert.IsTrue((await _broker.ChangeTrackAsync(FirstSection, true, track2, Dispatcher("A"), At(9, 50), Cancellation)).HasValue);
        Assert.AreEqual("2", FirstSection.Departure.DepartureTrack.Number);
        var restarted = await RestartAsync();

        Assert.AreEqual("2", restarted.TrainSections.Single(s => s.Previous is null).Departure.DepartureTrack.Number);
        await RunToDepartureFromAAsync(At(10, 0));
        Assert.IsFalse((await _broker.ChangeTrackAsync(FirstSection, true, FirstSection.From.Tracks[0], Dispatcher("A"), At(10, 1), Cancellation)).HasValue, "It has left.");
    }

    private TrainSection FirstSection => _broker.TrainSections.Single(s => s.Previous is null);

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().First(d => d.Signature == signature);

    private static OperatingTime At(int hours, int minutes) => new(1, new TimeSpan(hours, minutes, 0));

    private async Task RunToDepartureFromAAsync(OperatingTime departedAt)
    {
        await DoAsync("A", DispatchAction.AssignDriver, At(9, 55));
        await DoAsync("A", DispatchAction.Request, At(9, 58));
        await DoAsync("B", DispatchAction.Accept, At(9, 59));
        await DoAsync("A", DispatchAction.Depart, departedAt);
    }

    private async Task DoAsync(string signature, DispatchAction action, OperatingTime at)
    {
        var dispatcher = Dispatcher(signature);
        var available = _broker.GetDepartureActionsFor(dispatcher, 10).Concat(_broker.GetArrivalActionsFor(dispatcher, 10));
        var context = available.First(a => a.Action == action);
        var result = await _broker.ExecuteAsync(context, at, Cancellation);
        Assert.IsTrue(result.HasValue, $"{action} at {signature}: {string.Join(", ", result.Errors)}");
    }

    // A new broker on the same timetable and register, as when the server starts again. In a new process the timetable
    // gets the same ids; here, in the same process, it gets new ones, so the entries are read with the ids of the same
    // sections in the new broker: those of the same train starting at the same call.
    private async Task<Broker> RestartAsync()
    {
        var keysOfRecorded = _broker.TrainSections.ToDictionary(s => s.Id, Key);
        var register = new IdsOfRestarted(_register, keysOfRecorded);
        var restarted = new Broker(_data, register, NullLogger<Broker>.Instance);
        register.Restarted = restarted;
        await restarted.InitAsync(isRestart: true, Cancellation);
        return restarted;
    }

    private static (string, int) Key(TrainSection section) => (section.Departure.Train.Identity.ToString(), section.Departure.SequenceNumber);

    // Reads the recorded entries with the ids the sections have in the restarted broker when it replays them.
    private sealed class IdsOfRestarted(ITrainRegisterProvider recorded, Dictionary<int, (string, int)> keysOfRecorded) : ITrainRegisterProvider
    {
        public Broker? Restarted { get; set; }
        public bool HasEntries => recorded.HasEntries;
        public Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default) => recorded.RecordAsync(entry, cancellationToken);
        public Task ClearAsync(CancellationToken cancellationToken = default) => recorded.ClearAsync(cancellationToken);

        public async Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default)
        {
            var newIds = Restarted!.TrainSections.ToDictionary(Key, s => s.Id);
            var entries = await recorded.ReadAsync(cancellationToken);
            return [.. entries.Select(entry => entry switch
            {
                TrainActionEntry done when keysOfRecorded.TryGetValue(done.SectionId, out var key) => done with { SectionId = newIds[key] },
                TrackChangedEntry changed when keysOfRecorded.TryGetValue(changed.SectionId, out var key) => changed with { SectionId = newIds[key] },
                _ => entry,
            })];
        }
    }

    private sealed class FailingRegister : ITrainRegisterProvider
    {
        public bool HasEntries => false;
        public Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default) => throw new IOException("The disk is full.");
        public Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TrainRegisterEntry>>([]);
        public Task ClearAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
