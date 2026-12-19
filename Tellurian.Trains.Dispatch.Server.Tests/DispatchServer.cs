using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Models.Timetables;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The whole server in memory, with the Värnamo plan in place of the configured data source. Time comes only from what
// the test pushes through ITime, as it would from any other clock, or from the manual clock when asked for. Settings
// given replace the configured ones.
internal sealed class DispatchServer(bool manualClock = false, Action<Plan>? arrangePlan = null, IReadOnlyDictionary<string, string?>? settings = null) : IsolatedServer
{
    private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";

    public ITime Time => Services.GetRequiredService<ITime>();

    public async Task<IReadOnlyList<DispatcherSummaryData>> GetDispatchersAsync(CancellationToken cancellationToken) =>
        await CreateClient().GetFromJsonAsync("/api/v1/dispatchers", DispatchJsonContext.Default.ListDispatcherSummaryData, cancellationToken) ?? [];

    public async Task<DispatcherData> GetDispatcherAsync(string href, CancellationToken cancellationToken) =>
        await CreateClient().GetFromJsonAsync(href, DispatchJsonContext.Default.DispatcherData, cancellationToken)
        ?? throw new InvalidOperationException($"No dispatcher at {href}.");

    public async Task<StationDisplayData> GetStationDisplayAsync(string href, CancellationToken cancellationToken) =>
        await CreateClient().GetFromJsonAsync(href, DispatchJsonContext.Default.StationDisplayData, cancellationToken)
            ?? throw new InvalidOperationException($"No station page at {href}.");

    public async Task<ActionResultData> ExecuteAsync(ActionData action, CancellationToken cancellationToken)
    {
        using var response = await CreateClient().PostAsync(action.Href, content: null, cancellationToken);
        return await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.ActionResultData, cancellationToken)
            ?? throw new InvalidOperationException($"No result from {action.Href}.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("DataProvider:Source", "None");
        builder.UseSetting("Clock:Source", manualClock ? "Manual" : string.Empty);
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>()) builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            var plan = PlanFile.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, PlanFilePath)));
            arrangePlan?.Invoke(plan);
            services.AddSingleton<IBrokerDataProvider>(new TimetableBrokerDataProvider(plan));
        });
    }
}
