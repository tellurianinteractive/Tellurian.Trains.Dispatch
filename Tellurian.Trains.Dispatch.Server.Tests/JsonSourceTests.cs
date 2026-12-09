using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The Json data source: a Timetable Planner plan file, imported into a SQLite database the server runs from.
[TestClass]
public sealed class JsonSourceTests
{
    private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task APlanFile_IsImportedIntoADatabaseAndRunFrom()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"dispatch-{Guid.NewGuid():N}.db");
        try
        {
            await using (var server = new JsonSourceServer(databasePath))
            {
                var dispatchers = await server.CreateClient().GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, TestContext.CancellationToken);

                Assert.HasCount(14, dispatchers!);
                Assert.IsTrue(File.Exists(databasePath), "The plan file is imported into the database.");
            }
            // Pooled connections write the database's log into it when they close: the write time is taken after that.
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            var imported = File.GetLastWriteTimeUtc(databasePath);

            await using (var server = new JsonSourceServer(databasePath))
            {
                var dispatchers = await server.CreateClient().GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, TestContext.CancellationToken);

                Assert.HasCount(14, dispatchers!);
                Assert.AreEqual(imported, File.GetLastWriteTimeUtc(databasePath), "An unchanged plan file is not imported again.");
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(databasePath);
        }
    }

    private sealed class JsonSourceServer(string databasePath) : IsolatedServer
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("DataProvider:Source", "Json");
            builder.UseSetting("DataProvider:Json:FilePath", Path.Combine(AppContext.BaseDirectory, PlanFilePath));
            builder.UseSetting("DataProvider:Json:DatabaseFilePath", databasePath);
        }
    }
}
