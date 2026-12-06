using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// Loading the timetable on the start page, when the server has no data source: the plan file and the clock to follow.
[TestClass]
public sealed class PlanSetupTests
{
    private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";
    private const string ClockServer = "https://fastclock.azurewebsites.net";

    private string _setupFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestInitialize]
    public void CreateSetupFolder() => _setupFolder = Directory.CreateTempSubdirectory("dispatch-setup-").FullName;

    [TestCleanup]
    public void DeleteSetupFolder()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_setupFolder, recursive: true);
    }

    [TestMethod]
    public async Task WithoutADataSource_APlanFileAndClockAreLoadedOnce()
    {
        await using var server = new ServerWithoutDataSource(_setupFolder);
        var client = server.CreateClient();

        var before = await SetupAsync(client);
        Assert.IsTrue(before.CanLoadPlan);
        Assert.IsFalse(before.IsPlanLoaded);
        Assert.IsEmpty(await DispatchersAsync(client));

        using var response = await LoadPlanAsync(client, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath)), ClockServer, "Demo");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        Assert.HasCount(14, await DispatchersAsync(client), "The plan is dispatched from at once.");
        var after = await SetupAsync(client);
        Assert.AreEqual(new SetupData { IsPlanLoaded = true, CanLoadPlan = false, PlanName = after.PlanName, ClockServerUrl = ClockServer, ClockName = "Demo" }, after);
        using var again = await LoadPlanAsync(client, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath)), ClockServer, "Demo");
        Assert.AreEqual(HttpStatusCode.Conflict, again.StatusCode, "A loaded timetable is not replaced.");
    }

    [TestMethod]
    public async Task TheManualClock_StartsAtTheUploadedPlansStart()
    {
        await using var server = new ServerWithoutDataSource(_setupFolder, manualClock: true);
        var client = server.CreateClient();

        using var response = await LoadPlanAsync(client, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath)), ClockServer, "Demo");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var spiten = (await DispatchersAsync(client)).Single(d => d.Signature == "Spn");
        var clock = (await client.GetFromJsonAsync(spiten.Href, DispatchJsonContext.Default.DispatcherData, Cancellation))!.Clock;
        Assert.AreEqual(new ClockData { OperatingDay = 1, Time = "05:00", State = "Stopped", IsRunning = false }, clock);
    }

    [TestMethod]
    public async Task TheLoadedPlanAndClock_AreUsedAtTheNextStart()
    {
        await using (var first = new ServerWithoutDataSource(_setupFolder))
        {
            using var response = await LoadPlanAsync(first.CreateClient(), File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath)), ClockServer, "Demo");
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        }

        await using var next = new ServerWithoutDataSource(_setupFolder);
        var client = next.CreateClient();

        Assert.HasCount(14, await DispatchersAsync(client));
        var setup = await SetupAsync(client);
        Assert.IsTrue(setup.IsPlanLoaded);
        Assert.AreEqual("Demo", setup.ClockName);
    }

    [TestMethod]
    public async Task AFileThatIsNoPlan_IsRefused()
    {
        await using var server = new ServerWithoutDataSource(_setupFolder);
        var client = server.CreateClient();

        using var response = await LoadPlanAsync(client, Encoding.UTF8.GetBytes("""{ "not": "a plan" }"""), ClockServer, "Demo");
        var result = await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.SetupResultData, Cancellation);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.IsFalse(result!.Success);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Error));
        Assert.IsTrue((await SetupAsync(client)).CanLoadPlan, "Nothing is loaded.");
    }

    [TestMethod]
    public async Task AClockServerThatIsNoWebAddress_IsRefused()
    {
        await using var server = new ServerWithoutDataSource(_setupFolder);

        using var response = await LoadPlanAsync(server.CreateClient(), File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PlanFilePath)), "fastclock", "Demo");

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<SetupData> SetupAsync(HttpClient client) =>
        (await client.GetFromJsonAsync("/api/v1/setup", DispatchJsonContext.Default.SetupData, Cancellation))!;

    private async Task<List<DispatcherSummaryData>> DispatchersAsync(HttpClient client) =>
        (await client.GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, Cancellation))!;

    private async Task<HttpResponseMessage> LoadPlanAsync(HttpClient client, byte[] planFile, string clockServerUrl, string clockName)
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(planFile), "planFile", "plan.json" },
            { new StringContent(clockServerUrl), "clockServerUrl" },
            { new StringContent(clockName), "clockName" },
        };
        return await client.PostAsync("/api/v1/setup", form, Cancellation);
    }

    private sealed class ServerWithoutDataSource(string setupFolder, bool manualClock = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Clock:Source", manualClock ? "Manual" : string.Empty);
            builder.UseSetting("DataProvider:Source", string.Empty);
            builder.UseSetting("DataProvider:Database:FilePath", string.Empty);
            builder.UseSetting("Setup:Folder", setupFolder);
        }

        // Importing the plan can take longer than HttpClient's default 100 seconds while all tests run at once.
        protected override void ConfigureClient(HttpClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            base.ConfigureClient(client);
            client.Timeout = TimeSpan.FromMinutes(5);
        }
    }
}
