using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The dispatch state recorded for a restart, and one request at a time using the broker.
[TestClass]
public sealed class DispatchStateTests
{
    private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";
    private static readonly ClockTime Day2At0500 = ClockTime.InSession(2, TimeSpan.FromHours(5));

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task AnAction_IsRecordedInTheStateFolder()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);

        var result = await server.ExecuteAsync(await FirstActionAsync(server), Cancellation);

        Assert.IsTrue(result.Success, result.Error);
        var recorded = Directory.GetFiles(server.StateFolder, "*.csv").Select(f => new FileInfo(f)).Where(f => f.Length > 0).ToList();
        Assert.IsNotEmpty(recorded, "The action is recorded for a restart.");
    }

    [TestMethod]
    public async Task TheSameActionAtTheSameMoment_IsDoneOnce()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var action = await FirstActionAsync(server);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => server.ExecuteAsync(action, Cancellation)));

        Assert.AreEqual(1, results.Count(r => r.Success), "Only the first request finds the action available.");
    }

    [TestMethod]
    public async Task StateRecordedForAnotherTimetable_IsNotApplied()
    {
        var setupFolder = Directory.CreateTempSubdirectory("dispatch-setup-").FullName;
        try
        {
            string train;
            await using (var first = new ServerWithoutDataSource(setupFolder))
            {
                var client = first.CreateClient();
                // Importing the plan takes most of a minute, more when other tests run at the same time.
                client.Timeout = TimeSpan.FromMinutes(5);
                using var loaded = await LoadPlanAsync(client);
                Assert.AreEqual(HttpStatusCode.OK, loaded.StatusCode);
                var section = await FirstSectionWithActionAsync(client);
                train = section.Train;
                using var done = await client.PostAsync(section.Actions[0].Href, content: null, Cancellation);
                done.EnsureSuccessStatusCode();
            }
            var stateFolder = Path.Combine(setupFolder, "State");
            await File.WriteAllTextAsync(Path.Combine(stateFolder, "timetable.sha256"), "another timetable", Cancellation);

            await using var next = new ServerWithoutDataSource(setupFolder);
            var again = await FirstSectionWithActionAsync(next.CreateClient(), train);

            Assert.AreEqual("Planned", again.TrainState, "The train is as in the timetable.");
            Assert.IsFalse(Directory.GetFiles(stateFolder, "*.csv").Any(f => new FileInfo(f).Length > 0), "The state of the other timetable is cleared.");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(setupFolder, recursive: true);
        }
    }

    private async Task<ActionData> FirstActionAsync(DispatchServer server)
    {
        foreach (var dispatcher in await server.GetDispatchersAsync(Cancellation))
        {
            var data = await server.GetDispatcherAsync(dispatcher.Href, Cancellation);
            if (data.Departures.SelectMany(d => d.Actions).FirstOrDefault() is { } action) return action;
        }
        throw new AssertFailedException("No dispatcher has an action.");
    }

    private async Task<TrainSectionData> FirstSectionWithActionAsync(HttpClient client, string? train = null)
    {
        var dispatchers = (await client.GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, Cancellation))!;
        foreach (var dispatcher in dispatchers.OrderBy(d => d.Signature, StringComparer.Ordinal))
        {
            var data = (await client.GetFromJsonAsync($"{dispatcher.Href}?max=all", DispatchJsonContext.Default.DispatcherData, Cancellation))!;
            var section = data.Departures.FirstOrDefault(d => train is null ? d.Actions.Count > 0 : d.Train == train);
            if (section is not null) return section;
        }
        throw new AssertFailedException(train is null ? "No dispatcher has an action." : $"No departure of {train}.");
    }

    private async Task<HttpResponseMessage> LoadPlanAsync(HttpClient client)
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath))), "planFile", "plan.json" },
            { new StringContent("https://fastclock.azurewebsites.net"), "clockServerUrl" },
            { new StringContent("Demo"), "clockName" },
        };
        return await client.PostAsync("/api/v1/setup", form, Cancellation);
    }

    private sealed class ServerWithoutDataSource(string setupFolder) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("DataProvider:Source", "None");
            builder.UseSetting("DataProvider:Database:FilePath", string.Empty);
            builder.UseSetting("Setup:Folder", setupFolder);
            builder.UseSetting("Clock:Source", string.Empty);
        }
    }
}
