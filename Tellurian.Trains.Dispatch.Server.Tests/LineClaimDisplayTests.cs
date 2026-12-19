using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Simulation;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// A person dispatches Munkerød, in Denmark, where trains keep to the right, and simulated dispatchers the other stations.
[TestClass]
public sealed class LineClaimDisplayTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task WhenTheLineIsTaken_ThePageTellsByWhom_AndOffersTheLeftTrack_WhichTheNeighbourSees()
    {
        await using var server = new DispatchServer();
        _ = await server.GetDispatchersAsync(Cancellation);
        var broker = server.Services.GetRequiredService<IBroker>();
        var munkerod = broker.GetDispatchers().Single(d => d.Signature == "Mkd");
        var fullerup = broker.GetDispatchers().Single(d => d.Signature == "Ful");
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0, FreightEarlyChance = 0, StationsLeftToPeople = ["Mkd"] });
        var section = await DispatchMunkerodUntilTheLineIsTakenAsync(server, broker, simulator, munkerod);

        var row = await RowOfAsync(server, munkerod.Id, section, "d");

        Assert.IsTrue(row.StateNotes.Any(note => note.StartsWith("Strækningen er optaget af ", StringComparison.Ordinal)), string.Join(", ", row.StateNotes));
        var button = row.Buttons.Single(b => b.Action.Name == "requestothertrack");
        Assert.AreEqual("Anmod om venstre spor", button.Text);
        Assert.IsFalse(row.Buttons.Any(b => b.Action.Name == "request"));

        Assert.IsTrue((await server.ExecuteAsync(button.Action, Cancellation)).Success);

        Assert.Contains("På venstre spor", (await RowOfAsync(server, munkerod.Id, section, "d")).StateNotes);
        var atFullerup = await RowOfAsync(server, fullerup.Id, section, "a");
        Assert.Contains("På venstre spor", atFullerup.StateNotes);
        Assert.IsTrue(atFullerup.Buttons.Any(b => b.Action.Name == "accept"));
    }

    // The person mans, accepts, departs and marks arrivals at once, and requests trains to Fullerup as soon as possible.
    private async Task<TrainSection> DispatchMunkerodUntilTheLineIsTakenAsync(DispatchServer server, IBroker broker, DispatchSimulator simulator, IDispatcher munkerod)
    {
        for (var now = new OperatingTime(1, broker.ScheduleStartTime); now.TimeOfDay < TimeSpan.FromHours(20); now = now with { TimeOfDay = now.TimeOfDay + TimeSpan.FromMinutes(1) })
        {
            await simulator.DispatchAsync(now, Cancellation);
            var moment = now.InPeriod(broker.ScheduleStartTime);
            foreach (var section in broker.TrainSections.Where(s => s.ScheduledDepartureInPeriod(broker.ScheduleStartTime) - TimeSpan.FromMinutes(30) <= moment).ToList())
            {
                var actions = broker.GetActionsFor(section, munkerod).ToList();
                if (actions.Any(a => a.Action == DispatchAction.RequestOtherTrack) && section.To.Signature == "Ful")
                {
                    server.Time.Changed(ClockTime.InSession(1, now.TimeOfDay));
                    return section;
                }
                var isArrivalDue = section.ScheduledArrivalInPeriod(broker.ScheduleStartTime) <= moment;
                var due = actions.FirstOrDefault(a => a.Action is DispatchAction.AssignDriver or DispatchAction.Accept or DispatchAction.Request || a.Action == DispatchAction.Arrive && isArrivalDue);
                if (due is not null) await broker.ExecuteAsync(due, now, Cancellation);
            }
        }
        throw new AssertFailedException("No two trains are to leave for Fullerup at the same time.");
    }

    private async Task<TrainRowData> RowOfAsync(DispatchServer server, int dispatcherId, TrainSection section, string list)
    {
        var page = await server.CreateClient().GetFromJsonAsync($"/api/v1/dispatchers/{dispatcherId}/display?max=all", DispatchJsonContext.Default.StationDisplayData, Cancellation);
        return page!.Lists.SelectMany(l => l.Rows).Single(row => row.Key == $"{section.Id}-{list}");
    }
}
