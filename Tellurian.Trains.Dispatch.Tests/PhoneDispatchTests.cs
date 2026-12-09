using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

/// <summary>
/// Stations dispatched by phone, without a tablet: the dispatcher at the other end of the line does their part.
/// </summary>
[TestClass]
public class PhoneDispatchTests
{
    private Broker _broker = null!;
    private PhoneTestDataProvider _dataProvider = null!;
    private InMemoryCompositeStateProvider _stateProvider = null!;

    [TestInitialize]
    public async Task Setup()
    {
        _dataProvider = new PhoneTestDataProvider();
        _stateProvider = new InMemoryCompositeStateProvider();
        _broker = new Broker(_dataProvider, _stateProvider, NullLogger<Broker>.Instance);
        await _broker.InitAsync(isRestart: false);
    }

    [TestMethod]
    public async Task SendingToPhoneStationIsAcceptedDepartedAndArrivedBySender()
    {
        await ByPhone("B");
        var section = Section(101, "A", "B");
        await Do(section, "A", DispatchAction.AssignDriver);

        CollectionAssert.DoesNotContain(Actions(section, "A"), DispatchAction.Request);
        Assert.IsEmpty(Actions(section, "B"), "The phone station has nothing to do.");

        await Do(section, "A", DispatchAction.Accept);
        Assert.AreEqual(DispatchState.Accepted, section.State);
        await Do(section, "A", DispatchAction.Depart);
        Assert.AreEqual(DispatchState.Departed, section.State);
        Assert.AreEqual(TrainState.Running, section.Departure.Train.State);
        await Do(section, "A", DispatchAction.Arrive);
        Assert.AreEqual(DispatchState.Arrived, section.State);
    }

    [TestMethod]
    public async Task SendingToPhoneStationStillRequiresManning()
    {
        await ByPhone("B");
        var section = Section(101, "A", "B");

        var actions = Actions(section, "A");
        CollectionAssert.Contains(actions, DispatchAction.AssignDriver);
        CollectionAssert.DoesNotContain(actions, DispatchAction.Accept);
    }

    [TestMethod]
    public async Task ReceivingFromPhoneStationIsAcceptedAsTheGoAndArrived()
    {
        await ByPhone("B");
        var first = Section(101, "A", "B");
        await Do(first, "A", DispatchAction.AssignDriver);
        await Do(first, "A", DispatchAction.Accept);
        await Do(first, "A", DispatchAction.Depart);

        var section = Section(101, "B", "C");
        Assert.IsEmpty(Actions(section, "B"), "The phone station has nothing to do.");
        CollectionAssert.DoesNotContain(Actions(section, "C"), DispatchAction.Request);
        CollectionAssert.Contains(Actions(section, "C"), DispatchAction.Abort, "The other end aborts a train at the phone station.");

        await Do(section, "C", DispatchAction.Accept);
        Assert.AreEqual(DispatchState.Departed, section.State, "There is no departure from the phone station: accepting is the go.");
        await Do(section, "C", DispatchAction.Arrive);
        Assert.AreEqual(DispatchState.Arrived, section.State);
    }

    [TestMethod]
    public async Task NextTrainToPhoneStationWaitsUntilTheLastHasArrived()
    {
        await ByPhone("B");
        var first = Section(101, "A", "B");
        var next = Section(103, "A", "B");
        await Do(first, "A", DispatchAction.AssignDriver);
        await Do(next, "A", DispatchAction.AssignDriver);
        await Do(first, "A", DispatchAction.Accept);

        CollectionAssert.DoesNotContain(Actions(next, "A"), DispatchAction.Accept, "The line is taken once accepted.");
        await Do(first, "A", DispatchAction.Depart);
        CollectionAssert.DoesNotContain(Actions(next, "A"), DispatchAction.Accept, "The line is taken while the train is on its way.");

        await Do(first, "A", DispatchAction.Arrive);
        CollectionAssert.Contains(Actions(next, "A"), DispatchAction.Accept);
    }

    [TestMethod]
    public async Task OpposingTrainFromPhoneStationWaitsOnSingleTrack()
    {
        await ByPhone("B");
        var outbound = Section(101, "A", "B");
        var inbound = Section(202, "B", "A");
        await Do(outbound, "A", DispatchAction.AssignDriver);
        await Do(outbound, "A", DispatchAction.Accept);

        CollectionAssert.DoesNotContain(Actions(inbound, "A"), DispatchAction.Accept);
        await Do(outbound, "A", DispatchAction.Revoke);
        CollectionAssert.Contains(Actions(inbound, "A"), DispatchAction.Accept);
    }

    [TestMethod]
    public async Task TrainStartingAtPhoneStationIsNotCheckedForManning()
    {
        await ByPhone("B");
        var section = Section(202, "B", "A");
        var train = section.Departure.Train;

        Assert.AreEqual(TrainState.Manned, train.EffectiveState);
        var actions = Actions(section, "A");
        CollectionAssert.DoesNotContain(actions, DispatchAction.AssignDriver);
        CollectionAssert.Contains(actions, DispatchAction.Cancel, "The other end can cancel it, when told by phone.");

        await Do(section, "A", DispatchAction.Accept);
        Assert.AreEqual(TrainState.Running, train.State);
    }

    [TestMethod]
    public async Task SeveralPhoneStationsInARow()
    {
        await ByPhone("B");
        await ByPhone("C");
        var first = Section(101, "A", "B");
        var between = Section(101, "B", "C");
        var last = Section(101, "C", "D");

        Assert.IsTrue(between.IsOnlyByPhone);
        Assert.IsFalse(between.IsAwaitingDispatch, "No one marks the section between two phone stations.");
        Assert.IsEmpty(_broker.GetDispatchers().SelectMany(d => _broker.GetActionsFor(between, d)));

        await Do(first, "A", DispatchAction.AssignDriver);
        await Do(first, "A", DispatchAction.Accept);
        await Do(first, "A", DispatchAction.Depart);
        await Do(last, "D", DispatchAction.Accept);
        Assert.AreEqual(DispatchState.Departed, last.State);
        await Do(last, "D", DispatchAction.Arrive);
        Assert.AreEqual(DispatchState.Arrived, last.State);
    }

    [TestMethod]
    public async Task StationWithPhoneStationsOnBothSides()
    {
        await ByPhone("B");
        await ByPhone("D");
        var first = Section(101, "A", "B");
        await Do(first, "A", DispatchAction.AssignDriver);
        await Do(first, "A", DispatchAction.Accept);
        await Do(first, "A", DispatchAction.Depart);

        var inbound = Section(101, "B", "C");
        var outbound = Section(101, "C", "D");
        await Do(inbound, "C", DispatchAction.Accept);
        await Do(inbound, "C", DispatchAction.Arrive);
        await Do(outbound, "C", DispatchAction.Accept);
        await Do(outbound, "C", DispatchAction.Depart);
        await Do(outbound, "C", DispatchAction.Arrive);
        Assert.AreEqual(DispatchState.Arrived, outbound.State);
    }

    [TestMethod]
    public async Task WithTabletAgainTheTrainIsRequested()
    {
        await ByPhone("B");
        var section = Section(101, "A", "B");
        await Do(section, "A", DispatchAction.AssignDriver);
        await _broker.SetDispatchedByPhoneAsync(Dispatcher("B").Id, false);

        var actions = Actions(section, "A");
        CollectionAssert.Contains(actions, DispatchAction.Request);
        CollectionAssert.DoesNotContain(actions, DispatchAction.Accept);
    }

    [TestMethod]
    public async Task DispatchedByPhoneIsKeptOnRestart()
    {
        await ByPhone("B");
        var restarted = new Broker(_dataProvider, _stateProvider, NullLogger<Broker>.Instance);
        await restarted.InitAsync(isRestart: true);

        var station = restarted.GetDispatchers().OfType<StationDispatcher>().Single(d => d.Signature == "B").Station;
        Assert.IsTrue(station.IsDispatchedByPhone);
    }

    [TestMethod]
    public async Task UnknownDispatcherFails()
    {
        var result = await _broker.SetDispatchedByPhoneAsync(-1, true);
        Assert.IsFalse(result.HasValue);
    }

    private async Task ByPhone(string signature)
    {
        var result = await _broker.SetDispatchedByPhoneAsync(Dispatcher(signature).Id, true);
        Assert.IsTrue(result.HasValue);
    }

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);

    private TrainSection Section(int train, string from, string to) =>
        _broker.TrainSections.Single(s => s.Departure.Train.Identity.Number == train && s.From.Signature == from && s.To.Signature == to);

    private List<DispatchAction> Actions(TrainSection section, string signature) =>
        [.. _broker.GetActionsFor(section, Dispatcher(signature)).Select(a => a.Action)];

    private async Task Do(TrainSection section, string signature, DispatchAction action)
    {
        var context = _broker.GetActionsFor(section, Dispatcher(signature)).FirstOrDefault(a => a.Action == action);
        Assert.IsNotNull(context, $"{action} is not available to {signature} for {section}.");
        var result = await context.ExecuteAndRecordAsync(_stateProvider);
        Assert.IsTrue(result.HasValue, $"{action} failed for {section}.");
    }
}
