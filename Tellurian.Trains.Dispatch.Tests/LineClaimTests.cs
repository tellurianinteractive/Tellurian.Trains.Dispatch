using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Positions;

namespace Tellurian.Trains.Dispatch.Tests;

// One train at a time has each track of the line: 101 and 103 run from A to B, and 202 from B to A.
[TestClass]
public sealed class LineClaimTests
{
    private readonly RecordedRegister _register = new();
    private IBrokerDataProvider _data = null!;
    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task OnASingleTrack_NoOtherTrainIsRequested_UntilTheFirstHasArrived()
    {
        await StartAsync(tracks: 1);

        await DoAsync(101, "A", DispatchAction.Request);
        AssertCannotBeRequested(103, "A");
        AssertCannotBeRequested(202, "B");
        Assert.AreEqual(101, Section(103).LineTakenBy(_broker.TrainSections)?.Departure.Train.Identity.Number);

        await DoAsync(101, "B", DispatchAction.Accept);
        await DoAsync(101, "A", DispatchAction.Depart);
        AssertCannotBeRequested(103, "A");
        AssertCannotBeRequested(202, "B");

        await DoAsync(101, "B", DispatchAction.Arrive);
        Assert.IsTrue(Can(103, "A", DispatchAction.Request));
        Assert.IsTrue(Can(202, "B", DispatchAction.Request));
    }

    [TestMethod]
    [DataRow(DispatchAction.Reject, "B")]
    [DataRow(DispatchAction.Revoke, "A")]
    public async Task ARequestRejectedOrRevoked_FreesTheLine(DispatchAction action, string by)
    {
        await StartAsync(tracks: 1);
        await DoAsync(101, "A", DispatchAction.Request);

        await DoAsync(101, by, action);

        Assert.IsTrue(Can(103, "A", DispatchAction.Request));
    }

    [TestMethod]
    public async Task ACanceledTrain_FreesTheLine()
    {
        await StartAsync(tracks: 1);
        await DoAsync(101, "A", DispatchAction.Request);
        await DoAsync(101, "B", DispatchAction.Accept);

        await DoAsync(101, "A", DispatchAction.Cancel);

        Assert.IsTrue(Can(103, "A", DispatchAction.Request));
    }

    [TestMethod]
    public async Task OnDoubleTrack_TrainsMeet_AndTheOtherTrackIsForATrainWhoseOwnIsTaken()
    {
        await StartAsync(tracks: 2);
        Assert.IsFalse(Can(103, "A", DispatchAction.RequestOtherTrack), "Only when its own track is taken.");
        await DoAsync(101, "A", DispatchAction.Request);
        Assert.IsTrue(Can(202, "B", DispatchAction.Request), "Trains the other way have their own track.");
        Assert.IsFalse(Can(103, "A", DispatchAction.Request));

        await DoAsync(103, "A", DispatchAction.RequestOtherTrack);

        Assert.IsTrue(Section(103).IsOnOtherTrack);
        AssertCannotBeRequested(202, "B");
        await DoAsync(101, "B", DispatchAction.Accept);
        await DoAsync(103, "B", DispatchAction.Accept);
        await DoAsync(103, "A", DispatchAction.Depart);
        Assert.IsTrue(_broker.TrackUsesAt(null, TimeSpan.Zero).OfType<LineTrackUse>().All(use => use.IsOnOtherTrack == (use.Train.Identity.Number == 103)));
        await DoAsync(103, "B", DispatchAction.Arrive);
        Assert.IsTrue(Can(202, "B", DispatchAction.Request));
    }

    [TestMethod]
    public async Task TheOtherTrack_IsNotForATrain_WhenOneComesTheOtherWayOnIt()
    {
        await StartAsync(tracks: 2);
        await DoAsync(202, "B", DispatchAction.Request);
        await DoAsync(101, "A", DispatchAction.Request);

        AssertCannotBeRequested(103, "A");
    }

    [TestMethod]
    public async Task RejectedOnTheOtherTrack_ATrainIsRequestedOnItsOwnAgain()
    {
        await StartAsync(tracks: 2);
        await DoAsync(101, "A", DispatchAction.Request);
        await DoAsync(103, "A", DispatchAction.RequestOtherTrack);
        await DoAsync(101, "A", DispatchAction.Revoke);

        await DoAsync(103, "B", DispatchAction.Reject);

        Assert.IsFalse(Section(103).IsOnOtherTrack);
        Assert.IsTrue(Can(103, "A", DispatchAction.Request));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ATrainThatHasPassedASignal_IsFollowedByAnother(bool hasSignal)
    {
        await StartAsync(tracks: 1, hasSignal);
        await DoAsync(101, "A", DispatchAction.Request);
        await DoAsync(101, "B", DispatchAction.Accept);
        await DoAsync(101, "A", DispatchAction.Depart);
        AssertCannotBeRequested(103, "A");

        if (hasSignal) await DoAsync(101, "A", DispatchAction.Pass);

        Assert.AreEqual(hasSignal, Can(103, "A", DispatchAction.Request), "Places no dispatcher marks do not divide the line.");
        AssertCannotBeRequested(202, "B");
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public async Task TheOtherTrack_IsOnTheSideTrainsDoNotKeepTo(bool isLeftHand, bool isOtherTrackLeft)
    {
        await StartAsync(tracks: 2, isLeftHand: isLeftHand);

        Assert.AreEqual(isOtherTrackLeft, Section(101).IsOtherTrackLeft);
    }

    private async Task StartAsync(int tracks, bool hasSignal = false, bool isLeftHand = false)
    {
        _data = new LineTestDataProvider(tracks, hasSignal, isLeftHand);
        _broker = new Broker(_data, _register, NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        await DoAsync(101, "A", DispatchAction.AssignDriver);
        await DoAsync(103, "A", DispatchAction.AssignDriver);
        await DoAsync(202, "B", DispatchAction.AssignDriver);
    }

    private TrainSection Section(int number) => _broker.TrainSections.Single(s => s.Departure.Train.Identity.Number == number);

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);

    private bool Can(int number, string signature, DispatchAction action) =>
        _broker.GetActionsFor(Section(number), Dispatcher(signature)).Any(a => a.Action == action);

    private void AssertCannotBeRequested(int number, string signature) =>
        Assert.IsFalse(Can(number, signature, DispatchAction.Request) || Can(number, signature, DispatchAction.RequestOtherTrack), $"{number} is not to be requested.");

    private async Task DoAsync(int number, string signature, DispatchAction action)
    {
        var context = _broker.GetActionsFor(Section(number), Dispatcher(signature)).SingleOrDefault(a => a.Action == action);
        Assert.IsNotNull(context, $"{signature} cannot {action} {number}.");
        Assert.IsTrue((await _broker.ExecuteAsync(context, at: null, TestContext.CancellationToken)).HasValue);
    }

    private sealed class RecordedRegister : ITrainRegisterProvider
    {
        private readonly List<Register.TrainRegisterEntry> _entries = [];

        public bool HasEntries => _entries.Count > 0;

        public Task RecordAsync(Register.TrainRegisterEntry entry, CancellationToken cancellationToken = default)
        {
            _entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Register.TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Register.TrainRegisterEntry>>([.. _entries]);

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            _entries.Clear();
            return Task.CompletedTask;
        }
    }
}
