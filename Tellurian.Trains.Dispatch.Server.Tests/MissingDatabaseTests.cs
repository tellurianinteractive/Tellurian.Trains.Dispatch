using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// A database source whose database is missing or cannot be read: the start page asks for the plan file, which is
// imported into that database and dispatched from without a restart.
[TestClass]
public sealed class MissingDatabaseTests
{
    private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";

    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private string DatabasePath => Path.Combine(_folder, "schedule.db");

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("dispatch-database-").FullName;

    [TestCleanup]
    public void DeleteFolder()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task WithoutTheDatabase_TheUploadedPlanIsImportedIntoItAndDispatchedFrom()
    {
        await using (var server = new DatabaseServer(DatabasePath, _folder))
        {
            var client = server.CreateClient();
            Assert.IsTrue((await SetupAsync(client)).CanLoadPlan);

            using var response = await LoadPlanAsync(client);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.HasCount(14, await DispatchersAsync(client), "The timetable is dispatched from without a restart.");
            Assert.IsTrue(File.Exists(DatabasePath), "The plan is imported into the configured database.");
        }

        await using var next = new DatabaseServer(DatabasePath, _folder);
        Assert.HasCount(14, await DispatchersAsync(next.CreateClient()), "The next start loads the database.");
    }

    [TestMethod]
    public async Task WithoutADataSource_TheUploadedPlanIsStoredInTheConfiguredDatabase()
    {
        await using (var server = new ServerWithConfiguredDatabaseOnly(DatabasePath, _folder))
        {
            var client = server.CreateClient();
            using var response = await LoadPlanAsync(client);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.IsTrue(File.Exists(DatabasePath), "The plan is stored in the configured database.");
            Assert.IsEmpty(Directory.GetFiles(_folder, "V*.db"), "No database is named after the plan.");
        }

        await using var next = new ServerWithConfiguredDatabaseOnly(DatabasePath, _folder);
        Assert.HasCount(14, await DispatchersAsync(next.CreateClient()), "The next start loads the configured database.");
    }

    [TestMethod]
    public async Task WithAnUnreadableDatabase_ThePlanIsAskedForAndTheOldFileKept()
    {
        await File.WriteAllTextAsync(DatabasePath, "This is not a database.", Cancellation);
        await using var server = new DatabaseServer(DatabasePath, _folder);
        var client = server.CreateClient();

        Assert.IsTrue((await SetupAsync(client)).CanLoadPlan, "The server starts and asks for the plan.");
        using var response = await LoadPlanAsync(client);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.HasCount(14, await DispatchersAsync(client));
        Assert.HasCount(1, Directory.GetFiles(_folder, "schedule.db.unreadable-*"), "The unreadable file is kept under another name.");
    }

    private async Task<SetupData> SetupAsync(HttpClient client) =>
        (await client.GetFromJsonAsync("/api/v1/setup", DispatchJsonContext.Default.SetupData, Cancellation))!;

    private async Task<List<DispatcherSummaryData>> DispatchersAsync(HttpClient client) =>
        (await client.GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, Cancellation))!;

    private async Task<HttpResponseMessage> LoadPlanAsync(HttpClient client)
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, PlanFilePath), Cancellation)), "planFile", "plan.json" },
            { new StringContent("https://fastclock.azurewebsites.net"), "clockServerUrl" },
            { new StringContent("Demo"), "clockName" },
        };
        return await client.PostAsync("/api/v1/setup", form, Cancellation);
    }

    private sealed class ServerWithConfiguredDatabaseOnly(string databasePath, string setupFolder) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("DataProvider:Source", string.Empty);
            builder.UseSetting("DataProvider:Database:FilePath", databasePath);
            builder.UseSetting("Setup:Folder", setupFolder);
            builder.UseSetting("Clock:Source", string.Empty);
        }

        // Importing the plan can take longer than HttpClient's default 100 seconds while all tests run at once.
        protected override void ConfigureClient(HttpClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            base.ConfigureClient(client);
            client.Timeout = TimeSpan.FromMinutes(5);
        }
    }

    private sealed class DatabaseServer(string databasePath, string setupFolder) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("DataProvider:Source", "Database");
            builder.UseSetting("DataProvider:Database:FilePath", databasePath);
            builder.UseSetting("DataProvider:Database:ImportFilePath", string.Empty);
            builder.UseSetting("Setup:Folder", setupFolder);
            builder.UseSetting("Clock:Source", string.Empty);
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
