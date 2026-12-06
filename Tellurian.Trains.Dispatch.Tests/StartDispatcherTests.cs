using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;

namespace Tellurian.Trains.Dispatch.Tests;

// Only the dispatcher at a train's start mans and cancels it, with the junction test case: train 201 starts at A for C.
[TestClass]
public sealed class StartDispatcherTests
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
    public void TheStartStation_MansAndCancelsTheTrain()
    {
        Assert.AreEqual("A", Train201.StartDispatcher!.Signature);
        CollectionAssert.IsSubsetOf(new[] { DispatchAction.AssignDriver, DispatchAction.Cancel }, ActionsOf("A"));
    }

    [TestMethod]
    public void TheStationTheTrainRunsTo_CannotManOrCancelIt()
    {
        Assert.DoesNotContain(DispatchAction.AssignDriver, ActionsOf("C"));
        Assert.DoesNotContain(DispatchAction.Cancel, ActionsOf("C"));
    }

    [TestMethod]
    public void OnlyTheStartStation_UndoesManning()
    {
        Assert.IsTrue(_broker.GetActionsFor(Train201, Dispatcher("A")).Single(a => a.Action == DispatchAction.AssignDriver).Execute().HasValue);

        Assert.Contains(DispatchAction.UndoTrainState, ActionsOf("A"));
        Assert.DoesNotContain(DispatchAction.UndoTrainState, ActionsOf("C"));
    }

    private TrainSection Train201 => _broker.TrainSections.Single(s => s.Departure.Train.Identity.Number == 201);

    private List<DispatchAction> ActionsOf(string signature) =>
        [.. _broker.GetActionsFor(Train201, Dispatcher(signature)).Select(a => a.Action)];

    private IDispatcher Dispatcher(string signature) => _broker.GetDispatchers().Single(d => d.Signature == signature);
}
