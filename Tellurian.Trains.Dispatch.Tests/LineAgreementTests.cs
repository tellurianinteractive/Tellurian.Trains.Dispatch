using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Tests;

// Departing without a request, when the dispatchers at A and B have agreed on it: 101 and 103 run from A to B, and 202
// from B to A.
[TestClass]
public sealed class LineAgreementTests
{
    private readonly InMemoryTrainRegisterProvider _register = new();
    private LineTestDataProvider _data = null!;
    private Broker _broker = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task WhenAgreed_TrainsDepartWithoutARequest_BothWays_OneAtATimeOnEachTrack()
    {
        await StartAsync();
        await AgreeAsync();
        AssertActions(101, "A", DispatchAction.Depart);
        AssertActions(101, "B");

        await DoAsync(101, "A", DispatchAction.Depart);

        AssertActions(103, "A", DispatchAction.RequestOtherTrack);
        AssertActions(202, "B", DispatchAction.Depart);
        await DoAsync(202, "B", DispatchAction.Depart);
        AssertActions(103, "A");
        await DoAsync(101, "B", DispatchAction.Arrive);
        AssertActions(103, "A", DispatchAction.Depart);
    }

    [TestMethod]
    public async Task WhenAgreed_ATrainOnTheOtherTrack_IsRequestedAndAccepted_AndHoldsBackTrainsTheOtherWay()
    {
        await StartAsync();
        await AgreeAsync();
        await DoAsync(101, "A", DispatchAction.Depart);

        await DoAsync(103, "A", DispatchAction.RequestOtherTrack);

        AssertActions(202, "B");
        AssertActions(103, "B", DispatchAction.Accept, DispatchAction.Reject);
        await DoAsync(103, "B", DispatchAction.Reject);
        AssertActions(202, "B", DispatchAction.Depart);
    }

    [TestMethod]
    [DataRow("A")]
    [DataRow("B")]
    public async Task EitherStation_CanProposeIt_AndRevokeIt(string proposer)
    {
        await StartAsync();
        var other = proposer == "A" ? "B" : "A";
        AssertAgreement(proposer, LineAgreementState.None, LineAgreementAction.Propose);

        await DoAsync(proposer, LineAgreementAction.Propose);

        AssertAgreement(proposer, LineAgreementState.Proposed, LineAgreementAction.Revoke);
        AssertAgreement(other, LineAgreementState.ProposedByNeighbour, LineAgreementAction.Accept, LineAgreementAction.Reject);
        AssertActions(101, "A", DispatchAction.Request);

        await DoAsync(other, LineAgreementAction.Accept);
        AssertAgreement(proposer, LineAgreementState.Agreed, LineAgreementAction.Revoke);
        AssertAgreement(other, LineAgreementState.Agreed, LineAgreementAction.Revoke);

        await DoAsync(other, LineAgreementAction.Revoke);
        AssertAgreement(proposer, LineAgreementState.None, LineAgreementAction.Propose);
        AssertActions(101, "A", DispatchAction.Request);
    }

    [TestMethod]
    public async Task AProposal_CanBeRejected_AndNotAcceptedByTheOneWhoMadeIt()
    {
        await StartAsync();
        await DoAsync("A", LineAgreementAction.Propose);
        Assert.IsFalse((await TryAsync("A", LineAgreementAction.Accept)).HasValue);

        await DoAsync("B", LineAgreementAction.Reject);

        AssertAgreement("A", LineAgreementState.None, LineAgreementAction.Propose);
    }

    [TestMethod]
    public async Task WhenRevoked_ATrainOnTheLineArrives_AndTheNextIsRequested()
    {
        await StartAsync();
        await AgreeAsync();
        await DoAsync(101, "A", DispatchAction.Depart);

        await DoAsync("B", LineAgreementAction.Revoke);

        await DoAsync(101, "B", DispatchAction.Arrive);
        AssertActions(103, "A", DispatchAction.Request);
    }

    [TestMethod]
    public async Task ATrainRequestedBeforeItWasAgreed_IsFinishedAsRequested()
    {
        await StartAsync();
        await DoAsync(101, "A", DispatchAction.Request);
        await AgreeAsync();

        AssertActions(101, "A", DispatchAction.Revoke);
        await DoAsync(101, "B", DispatchAction.Accept);
        await DoAsync(101, "A", DispatchAction.Depart);

        Assert.AreEqual(DispatchState.Departed, Section(101).State);
    }

    [TestMethod]
    [DataRow(false, 2)]
    [DataRow(true, 1)]
    public async Task ItCannotBeProposed_WhenNotAllowed_OrOnASingleTrack(bool isAllowed, int tracks)
    {
        await StartAsync(isAllowed, tracks);

        Assert.IsEmpty(_broker.GetLineAgreementsFor(Dispatcher("A")));
        Assert.IsFalse((await TryAsync("A", LineAgreementAction.Propose)).HasValue);
        Assert.DoesNotContain(entry => entry is LineAgreementEntry, _broker.Register);
    }

    [TestMethod]
    public async Task AStationSetToBeDispatchedByPhone_EndsIt()
    {
        await StartAsync();
        await AgreeAsync();

        await _broker.SetDispatchedByPhoneAsync(Dispatcher("B").Id, true, TestContext.CancellationToken);
        Assert.IsEmpty(_broker.GetLineAgreementsFor(Dispatcher("A")));
        await _broker.SetDispatchedByPhoneAsync(Dispatcher("B").Id, false, TestContext.CancellationToken);

        AssertAgreement("A", LineAgreementState.None, LineAgreementAction.Propose);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AfterARestart_TheTrainIsOnTheLine_AndItIsStillAgreed_IfStillAllowed(bool isStillAllowed)
    {
        await StartAsync();
        await AgreeAsync();
        await DoAsync(101, "A", DispatchAction.Depart);

        var register = new IdsOfRestarted(_register, _broker);
        _broker = new Broker(_data, register, NullLogger<Broker>.Instance) { AllowsDepartureWithoutRequest = isStillAllowed };
        register.Restarted = _broker;
        await _broker.InitAsync(isRestart: true, TestContext.CancellationToken);

        Assert.AreEqual(DispatchState.Departed, Section(101).State);
        AssertActions(202, "B", isStillAllowed ? DispatchAction.Depart : DispatchAction.Request);
    }

    private async Task StartAsync(bool isAllowed = true, int tracks = 2)
    {
        _data = new LineTestDataProvider(tracks);
        _broker = new Broker(_data, _register, NullLogger<Broker>.Instance) { AllowsDepartureWithoutRequest = isAllowed };
        await _broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        await DoAsync(101, "A", DispatchAction.AssignDriver);
        await DoAsync(103, "A", DispatchAction.AssignDriver);
        await DoAsync(202, "B", DispatchAction.AssignDriver);
    }

    private async Task AgreeAsync()
    {
        await DoAsync("A", LineAgreementAction.Propose);
        await DoAsync("B", LineAgreementAction.Accept);
    }

    private TrainSection Section(int number) => _broker.TrainSections.Single(s => s.Departure.Train.Identity.Number == number);

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);

    private void AssertActions(int number, string signature, params DispatchAction[] expected) =>
        Assert.AreSequenceEqual(expected, _broker.GetActionsFor(Section(number), Dispatcher(signature)).Where(a => !a.IsTrainAction).Select(a => a.Action), $"{number} at {signature}");

    private void AssertAgreement(string signature, LineAgreementState state, params LineAgreementAction[] actions)
    {
        var agreement = _broker.GetLineAgreementsFor(Dispatcher(signature)).Single();
        Assert.AreEqual(state, agreement.State);
        Assert.AreSequenceEqual(actions, agreement.Actions);
    }

    private async Task DoAsync(int number, string signature, DispatchAction action)
    {
        var context = _broker.GetActionsFor(Section(number), Dispatcher(signature)).SingleOrDefault(a => a.Action == action);
        Assert.IsNotNull(context, $"{signature} cannot {action} {number}.");
        Assert.IsTrue((await _broker.ExecuteAsync(context, at: null, TestContext.CancellationToken)).HasValue);
    }

    private async Task DoAsync(string signature, LineAgreementAction action) =>
        Assert.IsTrue((await TryAsync(signature, action)).HasValue, $"{signature} cannot {action}.");

    private Task<Utilities.Option<LineAgreement>> TryAsync(string signature, LineAgreementAction action) =>
        _broker.ExecuteAsync(action, Dispatcher(signature), Dispatcher(signature == "A" ? "B" : "A").Id, at: null, TestContext.CancellationToken);
}
