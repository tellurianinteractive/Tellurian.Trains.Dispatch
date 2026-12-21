using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Register;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// Departing without a request on the double track between Munkerød and Fullerup, through the web service.
[TestClass]
public sealed class LineAgreementTests
{
    private const string Setting = "Dispatching:AllowDepartureWithoutRequest";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task UnlessTheServerAllowsIt_NothingIsShown_AndItCannotBeProposed()
    {
        await using var server = new DispatchServer();
        var (munkerod, fullerup) = await StationsAsync(server);

        Assert.IsEmpty((await server.GetStationDisplayAsync(munkerod.Display, Cancellation)).LineAgreements);
        using var response = await server.CreateClient().PostAsync($"{munkerod.Href}/lines/{fullerup.Id}/without-request/propose", content: null, Cancellation);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task Proposed_TheNeighbourIsAsked_AndWhenItAccepts_TrainsAreNotRequested()
    {
        await using var server = AllowingServer();
        var (munkerod, fullerup) = await StationsAsync(server);

        await PressAsync(server, munkerod, "Fullerup", "propose");
        Assert.IsTrue((await AgreementAsync(server, fullerup, "Munkerød")).IsWaitingForAnswer);
        Assert.IsFalse((await AgreementAsync(server, munkerod, "Fullerup")).IsWaitingForAnswer);
        await PressAsync(server, fullerup, "Munkerød", "accept");

        var departures = (await server.GetDispatcherAsync($"{munkerod.Href}?max=all", Cancellation)).Departures;
        Assert.IsTrue(departures.Where(s => s.To == "Ful").All(s => s.IsWithoutRequest));
        Assert.IsFalse(departures.Where(s => s.To != "Ful").Any(s => s.IsWithoutRequest), "Only on that line.");
        var broker = server.Services.GetRequiredService<IBroker>();
        Assert.HasCount(2, broker.Register.OfType<LineAgreementEntry>());
        await PressAsync(server, munkerod, "Fullerup", "revoke");
        Assert.IsFalse((await server.GetDispatcherAsync(munkerod.Href, Cancellation)).Departures.Any(s => s.IsWithoutRequest));
    }

    private static DispatchServer AllowingServer() => new(settings: new Dictionary<string, string?> { [Setting] = "true" });

    private async Task<(DispatcherSummaryData Munkerod, DispatcherSummaryData Fullerup)> StationsAsync(DispatchServer server)
    {
        var stations = await server.GetDispatchersAsync(Cancellation);
        return (stations.Single(s => s.Signature == "Mkd"), stations.Single(s => s.Signature == "Ful"));
    }

    private async Task<LineAgreementDisplayData> AgreementAsync(DispatchServer server, DispatcherSummaryData station, string neighbour) =>
        (await server.GetStationDisplayAsync(station.Display, Cancellation)).LineAgreements.Single(line => line.Neighbour == neighbour);

    private async Task PressAsync(DispatchServer server, DispatcherSummaryData station, string neighbour, string action)
    {
        var button = (await AgreementAsync(server, station, neighbour)).Buttons.Single(b => b.Action.Name == action);
        Assert.IsTrue((await server.ExecuteAsync(button.Action, Cancellation)).Success);
    }
}
