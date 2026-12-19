using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Simulation;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The overview of where every train is, with the Värnamo plan: its diagram, and the timetable stretches chosen.
[TestClass]
public sealed partial class TrainOverviewTests
{
    private const string Overview = "/api/v1/trains/overview";
    private const string Reserved = "#008000";
    private const string Occupied = "#FF0000";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task TheWholeLayout_IsShownWhenNoStretchIsChosen()
    {
        await using var server = new DispatchServer();

        var overview = await GetOverviewAsync(server, Overview);

        Assert.HasCount(31, Places(overview));
        Assert.IsEmpty(Numbers(overview), "No train is manned.");
        Assert.IsEmpty(TrackColors(overview).Intersect([Reserved, Occupied]));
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
        Assert.AreEqual("Ful,Mkd,Sbg", string.Join(',', Places(one)));
        Assert.IsNull(one.Stretches.Single(s => s.Text == denmark.Text).Value, "Turning off the only one shows the whole layout.");

        var two = await GetOverviewAsync(server, Href(one.Stretches.Single(s => s.Text.StartsWith('2'))));
        Assert.AreEqual("Ful,Isy,Mkd,Sbg", string.Join(',', Places(two)));
        Assert.HasCount(2, two.Stretches.Where(s => s.IsSelected));
    }

    [TestMethod]
    public async Task AnUnknownStretch_IsLeftOut()
    {
        await using var server = new DispatchServer();

        Assert.HasCount(31, Places(await GetOverviewAsync(server, $"{Overview}?stretches=abc,9999")));
    }

    [TestMethod]
    public async Task MannedTrains_AreOnTheDiagram_OfTheirStretchesOnly()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.InSession(2, new TimeSpan(5, 0, 0)));
        var station = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");
        var data = await server.GetDispatcherAsync($"{station.Href}?max=all", Cancellation);
        var starting = data.Departures.Where(d => d.Actions.Any(a => a.Name == "assigndriver")).Take(3).ToList();
        Assert.HasCount(3, starting);
        foreach (var train in starting)
            Assert.IsTrue((await server.ExecuteAsync(train.Actions.Single(a => a.Name == "assigndriver"), Cancellation)).Success);
        var numbers = starting.Select(train => DigitsAtEnd().Match(train.Train).Value).Order(StringComparer.Ordinal).ToArray();

        var overview = await GetOverviewAsync(server, Overview);

        Assert.AreSequenceEqual(numbers, Numbers(overview));
        Assert.Contains(Occupied, TrackColors(overview));
        var told = overview.Diagram!.Trains.SelectMany(spot => spot.Trains).ToList();
        Assert.AreSequenceEqual(starting.Select(train => DigitsAtEnd().Match(train.Train).Value).Order(StringComparer.Ordinal), told.Select(train => DigitsAtEnd().Match(train.Identity).Value).Order(StringComparer.Ordinal));
        Assert.IsTrue(told.All(train => train.Operator.Length > 0 && train.Destination.Length > 0));
        Assert.IsTrue(overview.Diagram.Trains.All(spot => spot.Left >= 0 && spot.Top >= 0 && spot.Left + spot.Width <= 100 && spot.Top + spot.Height <= 100), "All are within the diagram.");
        Assert.IsEmpty(Numbers(await GetOverviewAsync(server, Href(Stretch(overview, "1 ")))));
        Assert.AreSequenceEqual(numbers, Numbers(await GetOverviewAsync(server, Href(Stretch(overview, "3 ")))));
    }

    // With trains all over the layout, each active one is in red where it is, and in green as far as it is cleared.
    [TestMethod]
    public async Task EveryActiveTrain_IsOnTheDiagram()
    {
        await using var server = new DispatchServer();
        var (broker, now) = await SimulateUntilAsync(server, (broker, positions) =>
            positions.OfType<TrainBetweenPlaces>().Count() >= 2 && positions.OfType<TrainAtPlace>().Any() && OverriddenIn(positions).Count == 0 &&
            broker.TrainSections.Any(s => s.State == DispatchState.Accepted));

        var overview = await GetOverviewAsync(server, Overview);

        Assert.AreSequenceEqual(broker.TrainPositionsAt(now, ShownAfterArrival).Select(p => $"{p.Train.Identity.Number}").Order(StringComparer.Ordinal), Numbers(overview));
        Assert.Contains(Occupied, TrackColors(overview));
        var cleared = Numbers(overview, Reserved);
        Assert.IsNotEmpty(cleared);
        Assert.IsEmpty(cleared.Except(broker.TrackUsesAt(now, ShownAfterArrival).Where(use => !use.IsOccupied).Select(use => $"{use.Train.Identity.Number}")));
    }

    [TestMethod]
    public async Task ATrainToLeave_IsShownInsteadOfOneThatHasEndedOnTheSameTrack()
    {
        await using var server = new DispatchServer();
        var (broker, now) = await SimulateUntilAsync(server, (_, positions) => OverriddenIn(positions).Count > 0);
        var positions = broker.TrainPositionsAt(now, ShownAfterArrival);
        var overridden = OverriddenIn(positions).Select(p => $"{p.Train.Identity.Number}").ToList();

        var overview = await GetOverviewAsync(server, Overview);

        Assert.AreSequenceEqual(positions.Select(p => $"{p.Train.Identity.Number}").Except(overridden).Order(StringComparer.Ordinal), Numbers(overview));
    }

    private static readonly TimeSpan ShownAfterArrival = TimeSpan.FromMinutes(10);

    // The trains that have ended their run on a track where another is to leave.
    private static List<TrainAtPlace> OverriddenIn(IReadOnlyList<TrainPosition> positions)
    {
        var atPlaces = positions.OfType<TrainAtPlace>().ToList();
        return [.. atPlaces.Where(ended => ended.Next is null && atPlaces.Any(other => other.Next is not null && other.Place.Equals(ended.Place) && other.Track == ended.Track))];
    }

    // Lets simulated dispatchers work until the trains are as wanted, and sets the clock to that time.
    private async Task<(IBroker Broker, OperatingTime Now)> SimulateUntilAsync(DispatchServer server, Func<IBroker, IReadOnlyList<TrainPosition>, bool> isReached)
    {
        _ = await server.GetDispatchersAsync(Cancellation);
        var broker = server.Services.GetRequiredService<IBroker>();
        var simulator = new DispatchSimulator(broker, new SimulatorSettings { DelayChance = 0, FreightEarlyChance = 0 });
        var end = broker.ScheduleStartTime + TimeSpan.FromHours(12);
        for (var now = new OperatingTime(1, broker.ScheduleStartTime); now.TimeOfDay < end; now = now with { TimeOfDay = now.TimeOfDay + TimeSpan.FromMinutes(1) })
        {
            await simulator.DispatchAsync(now, Cancellation);
            if (!isReached(broker, broker.TrainPositionsAt(now, ShownAfterArrival))) continue;
            server.Time.Changed(ClockTime.InSession(1, now.TimeOfDay));
            return (broker, now);
        }
        throw new AssertFailedException("The trains are never as wanted.");
    }

    // The test client keeps cookies, as a browser does.
    [TestMethod]
    public async Task TheChosenLanguage_IsKept_BeforeTheOneTheBrowserAsksFor()
    {
        await using var server = new DispatchServer();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", "de");
        async Task<string> WholeLayoutAsync() =>
            (await client.GetFromJsonAsync(Overview, DispatchJsonContext.Default.TrainOverviewDisplayData, Cancellation))!.Stretches[0].Text;
        Assert.AreEqual("Gesamte Anlage", await WholeLayoutAsync());

        using var chosen = await client.PostAsync("/api/v1/texts/language/sv", null, Cancellation);
        Assert.AreEqual(HttpStatusCode.NoContent, chosen.StatusCode);
        Assert.AreEqual("Hela anläggningen", await WholeLayoutAsync());
        Assert.AreEqual("sv", (await client.GetFromJsonAsync("/api/v1/texts", DispatchJsonContext.Default.TextsData, Cancellation))!.Language);

        using var unknown = await client.PostAsync("/api/v1/texts/language/xx", null, Cancellation);
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.AreEqual("Hela anläggningen", await WholeLayoutAsync());
    }

    private static StretchChoiceData Stretch(TrainOverviewDisplayData overview, string start) =>
        overview.Stretches.Single(s => s.Text.StartsWith(start, StringComparison.Ordinal));

    private static string Href(StretchChoiceData stretch) => $"{Overview}?stretches={stretch.Value}";

    private static IEnumerable<XElement> Elements(TrainOverviewDisplayData overview, string name) =>
        XElement.Parse(overview.Diagram!.Svg).Descendants().Where(element => element.Name.LocalName == name);

    // The signatures are the largest texts, and the train numbers those in a monospaced font.
    private static string[] Places(TrainOverviewDisplayData overview) =>
        [.. Elements(overview, "text").Where(t => t.Attribute("font-size")?.Value == "14").Select(t => t.Value).Order(StringComparer.Ordinal)];

    // Of the trains where they are, or where they are cleared to, without delays; trains on the same track are written together.
    private static string[] Numbers(TrainOverviewDisplayData overview, string color = Occupied) =>
        [.. Elements(overview, "text")
            .Where(t => t.Attribute("font-family")?.Value.Contains("monospace", StringComparison.Ordinal) == true && t.Attribute("fill")?.Value == color)
            .SelectMany(t => t.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Select(word => word.Trim('▶', '◀', '▲', '▼', '\uFE0E'))
            .Where(word => word.Length > 0 && char.IsDigit(word[0]))
            .Distinct()
            .Order(StringComparer.Ordinal)];

    private static string[] TrackColors(TrainOverviewDisplayData overview) =>
        [.. Elements(overview, "line").Select(line => line.Attribute("stroke")!.Value).Distinct()];

    private async Task<TrainOverviewDisplayData> GetOverviewAsync(DispatchServer server, string href) =>
        await server.CreateClient().GetFromJsonAsync(href, DispatchJsonContext.Default.TrainOverviewDisplayData, Cancellation)
            ?? throw new AssertFailedException($"No overview at {href}.");

    [GeneratedRegex(@"\d+$")]
    private static partial Regex DigitsAtEnd();
}
