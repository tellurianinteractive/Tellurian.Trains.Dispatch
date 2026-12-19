using System.Globalization;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The train register a station's page links to, and how late trains are, with the Värnamo plan.
[TestClass]
public sealed class TrainRegisterTests
{
    private const string RegisterFile = "train-register.csv";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task AnAction_IsInTheRegisterOfTheStation_WithTheClocksTime()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.InSession(2, new TimeSpan(5, 0, 0)));
        var (dispatcher, section) = await FirstDepartureWithActionAsync(server);

        var result = await server.ExecuteAsync(section.Actions[0], Cancellation);

        Assert.IsTrue(result.Success, result.Error);
        var display = await server.GetStationDisplayAsync($"{dispatcher.Href}/display", Cancellation);
        var register = await GetRegisterAsync(server, display.Register);
        var row = register.Rows.Single();
        Assert.AreEqual(section.Train, row.Train);
        Assert.IsNotNull(row.Time);
        Assert.EndsWith("05:00", row.Time);
        Assert.AreEqual(dispatcher.StationName, row.By);
        Assert.IsGreaterThan(0L, new FileInfo(Path.Combine(server.StateFolder, RegisterFile)).Length, "The action is recorded for a restart.");
    }

    [TestMethod]
    public async Task ARegister_WithNothingDone_IsEmpty()
    {
        await using var server = new DispatchServer();
        var dispatchers = await server.GetDispatchersAsync(Cancellation);

        var register = await GetRegisterAsync(server, $"{dispatchers[0].Href}/register");

        Assert.IsEmpty(register.Rows);
        Assert.AreEqual(dispatchers[0].StationName, register.StationName);
    }

    // From an hour, the time is in hours and minutes.
    [TestMethod]
    [DataRow(6, "−6 min")]
    [DataRow(59, "−59 min")]
    [DataRow(60, "−1:00")]
    [DataRow(65, "−1:05")]
    public async Task ATrainWhoseTimeHasPassed_ShowsHowLateItIs(int minutes, string expected)
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.InSession(1, new TimeSpan(5, 0, 0)));
        var (dispatcher, section) = await FirstDepartureWithActionAsync(server);
        var scheduled = TimeSpan.ParseExact(section.ScheduledDeparture, @"hh\:mm", CultureInfo.InvariantCulture);

        server.Time.Changed(ClockTime.InSession(1, scheduled + TimeSpan.FromMinutes(minutes)));

        var data = await server.GetDispatcherAsync($"{dispatcher.Href}?max=all", Cancellation);
        var late = data.Departures.Single(d => d.Id == section.Id);
        Assert.AreEqual(minutes, late.DelayMinutes);
        var display = await server.GetStationDisplayAsync($"{dispatcher.Href}/display?max=all", Cancellation);
        var row = display.Lists.SelectMany(l => l.Rows).Single(r => r.Key == $"{section.Id}-d");
        Assert.AreEqual(new PunctualityData(expected, "behind"), row.Punctuality);
        Assert.IsTrue(row.IsDelayed);
    }

    private async Task<(DispatcherSummaryData Dispatcher, TrainSectionData Section)> FirstDepartureWithActionAsync(DispatchServer server)
    {
        foreach (var dispatcher in (await server.GetDispatchersAsync(Cancellation)).OrderBy(d => d.Signature, StringComparer.Ordinal))
        {
            var data = await server.GetDispatcherAsync(dispatcher.Href, Cancellation);
            if (data.Departures.FirstOrDefault(d => d.Actions.Count > 0 && d.DepartedFrom is null) is { } section) return (dispatcher, section);
        }
        throw new AssertFailedException("No dispatcher has a departure with an action.");
    }

    private async Task<TrainRegisterDisplayData> GetRegisterAsync(DispatchServer server, string href) =>
        await server.CreateClient().GetFromJsonAsync(href, DispatchJsonContext.Default.TrainRegisterDisplayData, Cancellation)
            ?? throw new AssertFailedException($"No register at {href}.");
}
