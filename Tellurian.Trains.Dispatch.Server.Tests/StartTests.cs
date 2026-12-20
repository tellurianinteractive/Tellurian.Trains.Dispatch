using System.Net.Http.Headers;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// A client needs to know only the server's address: its root links to the rest, and is still the GUI in a browser.
[TestClass]
public sealed class StartTests
{
    // What browsers send when going to an address.
    private const string BrowserAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    [DataRow(null)]
    [DataRow("*/*")]
    [DataRow("application/json")]
    public async Task AClient_GetsLinksThatWork(string? accept)
    {
        await using var server = new DispatchServer();
        using var client = server.CreateClient();
        if (accept is not null) client.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(accept));

        var start = await client.GetFromJsonAsync("/", DispatchJsonContext.Default.StartData, Cancellation);

        Assert.IsNotNull(start);
        Assert.IsNotEmpty((await client.GetFromJsonAsync(start.Stations, DispatchJsonContext.Default.ListDispatcherSummaryData, Cancellation))!);
        foreach (var href in new[] { start.TrainOverview, start.Events, start.Texts, start.Setup, start.Description })
        {
            using var response = await client.GetAsync(href, HttpCompletionOption.ResponseHeadersRead, Cancellation);
            Assert.IsTrue(response.IsSuccessStatusCode, href);
            Assert.AreNotEqual("text/html", response.Content.Headers.ContentType?.MediaType, href);
        }
    }

    [TestMethod]
    public async Task ABrowser_GetsTheDispatcherPages()
    {
        await using var server = new DispatchServer();
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("Accept", BrowserAccept);

        using var root = await client.GetAsync("/", Cancellation);
        var page = await root.Content.ReadAsStringAsync(Cancellation);

        Assert.AreEqual("text/html", root.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Accept", root.Headers.Vary);
        Assert.AreEqual(await client.GetStringAsync("/stations/1", Cancellation), page);
    }
}
