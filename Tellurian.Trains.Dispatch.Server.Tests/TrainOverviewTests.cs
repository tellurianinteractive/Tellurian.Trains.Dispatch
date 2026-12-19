using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Simulation;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The overview of where every train is, with the Värnamo plan: its map, and the timetable stretches chosen.
[TestClass]
public sealed class TrainOverviewTests
{
    private const string Overview = "/api/v1/trains/overview";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task TheWholeLayout_IsShownWhenNoStretchIsChosen()
    {
        await using var server = new DispatchServer();

        var overview = await GetOverviewAsync(server, Overview);

        Assert.IsEmpty(overview.Rows, "No train is manned.");
        Assert.HasCount(31, overview.Map!.Places);
        Assert.HasCount(10, overview.Stretches);
        Assert.AreEqual((null, true), (overview.Stretches[0].Value, overview.Stretches[0].IsSelected));
        Assert.AreEqual("1 Danmark", overview.Stretches[1].Text);
        Assert.AreEqual("#8B0000", overview.Stretches[1].Color);
    }

    [TestMethod]
    public async Task ChosenStretches_AreShownTogether_AndCanBeTurnedOnAndOff()
    {
        await using var server = new DispatchServer();
        var all = await GetOverviewAsync(server, Overview);
        var denmark = all.Stretches.Single(s => s.Text.StartsWith("1 ", StringComparison.Ordinal));

        var one = await GetOverviewAsync(server, Href(denmark));
        Assert.AreEqual("Ful,Mkd,Sbg", Places(one));
        Assert.IsLessThan(all.Map!.Width * all.Map.Height, one.Map!.Width * one.Map.Height, "The map is of the part shown.");
        Assert.IsNull(one.Stretches.Single(s => s.Text == denmark.Text).Value, "Turning off the only one shows the whole layout.");

        var two = await GetOverviewAsync(server, Href(one.Stretches.Single(s => s.Text.StartsWith('2'))));
        Assert.AreEqual("Ful,Isy,Mkd,Sbg", Places(two));
        Assert.HasCount(2, two.Stretches.Where(s => s.IsSelected));
    }

    [TestMethod]
    public async Task AnUnknownStretch_IsLeftOut()
    {
        await using var server = new DispatchServer();

        var overview = await GetOverviewAsync(server, $"{Overview}?stretches=abc,9999");

        Assert.HasCount(31, overview.Map!.Places);
    }

    [TestMethod]
    public async Task MannedTrains_AreOnTheMapAndInTheList_OfTheirStretchesOnly()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.InSession(2, new TimeSpan(5, 0, 0)));
        var station = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");
        var data = await server.GetDispatcherAsync($"{station.Href}?max=all", Cancellation);
        var starting = data.Departures.Where(d => d.Actions.Any(a => a.Name == "assigndriver")).Take(3).ToList();
        Assert.HasCount(3, starting);
        foreach (var train in starting)
            Assert.IsTrue((await server.ExecuteAsync(train.Actions.Single(a => a.Name == "assigndriver"), Cancellation)).Success);

        var overview = await GetOverviewAsync(server, Overview);

        Assert.AreSequenceEqual(starting.Select(t => t.Train).Order().ToArray(), overview.Rows.Select(r => r.Train).Order().ToArray());
        Assert.IsTrue(overview.Rows.All(r => r.Where == "Nättelund" && !r.IsOnLine));
        Assert.IsTrue(overview.Map!.Trains.All(b => !b.Text.Any(Arrows.Contains)), "No arrow before the trains leave.");
        var boxes = overview.Map!.Trains;
        Assert.HasCount(3, boxes);
        Assert.IsFalse(boxes.Any(a => boxes.Any(b => a != b && a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height)), "No train covers another.");
        Assert.IsTrue(boxes.All(b => b.Y >= overview.Map.Y && b.Y + b.Height <= overview.Map.Y + overview.Map.Height), "All are within the map.");

        var denmark = await GetOverviewAsync(server, Href(overview.Stretches.Single(s => s.Text.StartsWith("1 ", StringComparison.Ordinal))));
        Assert.IsEmpty(denmark.Rows);
        Assert.IsEmpty(denmark.Map!.Trains);
        var main = await GetOverviewAsync(server, Href(overview.Stretches.Single(s => s.Text.StartsWith("3 ", StringComparison.Ordinal))));
        Assert.HasCount(3, main.Rows);
    }

    [TestMethod]
    public async Task TrainsOnTheirWay_HaveAnArrow_AlsoAtAPlace()
    {
        await using var server = new DispatchServer();
        _ = await server.GetDispatchersAsync(Cancellation);
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0, FreightEarlyChance = 0 });
        var now = new OperatingTime(1, broker.ScheduleStartTime);
        while (!broker.TrainPositionsAt(now, TimeSpan.FromMinutes(10)).OfType<TrainAtPlace>().Any(at => at.Next is not null))
        {
            now = now with { TimeOfDay = now.TimeOfDay + TimeSpan.FromMinutes(1) };
            await simulator.DispatchAsync(now, Cancellation);
        }
        server.Time.Changed(ClockTime.InSession(1, now.TimeOfDay));

        var overview = await GetOverviewAsync(server, Overview);

        var onTheirWay = overview.Rows.Where(r => !r.IsOnLine && overview.Map!.Trains.Single(b => b.Key == r.Key).Text.Any(Arrows.Contains)).ToList();
        Assert.IsNotEmpty(onTheirWay, "A train at a place along its run has an arrow.");
        Assert.IsTrue(overview.Map!.Trains.Where(b => b.IsOnLine).All(b => b.Text.Any(Arrows.Contains)));
    }

    private static readonly char[] Arrows = ['◀', '▶', '▲', '▼'];

    private static string Href(StretchChoiceData stretch) => $"{Overview}?stretches={stretch.Value}";

    private static string Places(TrainOverviewDisplayData overview) =>
        string.Join(',', overview.Map!.Places.Select(p => p.Signature).Order(StringComparer.Ordinal));

    private async Task<TrainOverviewDisplayData> GetOverviewAsync(DispatchServer server, string href) =>
        await server.CreateClient().GetFromJsonAsync(href, DispatchJsonContext.Default.TrainOverviewDisplayData, Cancellation)
            ?? throw new AssertFailedException($"No overview at {href}.");
}
