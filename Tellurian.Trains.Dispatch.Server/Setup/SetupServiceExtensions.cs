using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Csv;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Services;

namespace Tellurian.Trains.Dispatch.Server.Setup;

public static class SetupServiceExtensions
{
    extension(IServiceCollection services)
    {
        // The setup on the start page. Always registered, so the start page can tell whether a plan can be loaded.
        public IServiceCollection AddSetup()
        {
            services.AddSingleton<SetupStore>();
            services.AddSingleton<PlanSetupService>();
            return services;
        }

        // The broker, and the train register: every action, recorded in a CSV file in the state folder before it is done
        // and replayed when the server starts, so a restart continues where it stopped. The lock lets one request at a
        // time use the broker.
        public IServiceCollection AddDispatchState()
        {
            services.AddSingleton<BrokerLock>();
            services.AddSingleton<ITrainRegisterProvider>(sp => new CsvTrainRegisterProvider(sp.GetRequiredService<SetupStore>().StateFolder));
            services.AddSingleton<IBroker>(sp => new Broker(
                sp.GetRequiredService<IBrokerDataProvider>(),
                sp.GetRequiredService<ITrainRegisterProvider>(),
                sp.GetRequiredService<ILogger<Broker>>(),
                sp.GetRequiredService<TimeProvider>())
            {
                AllowsDepartureWithoutRequest = sp.GetRequiredService<IOptions<DispatchingSettings>>().Value.AllowDepartureWithoutRequest,
            });
            return services;
        }

        // The data source when none is configured: the plan loaded on the start page. It is kept in the configured
        // database (DataProvider:Database:FilePath) when there is one, otherwise in one named after the plan.
        public IServiceCollection AddUploadedPlanDataProvider()
        {
            services.AddSingleton(sp =>
            {
                var configured = sp.GetRequiredService<IConfiguration>()["DataProvider:Database:FilePath"];
                var contentRoot = sp.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
                var configuredPath = string.IsNullOrWhiteSpace(configured) ? null
                    : Path.IsPathRooted(configured) ? configured : Path.Combine(contentRoot, configured);
                var databasePath = configuredPath ?? sp.GetRequiredService<SetupStore>().Load().PlanDatabasePath;
                IBrokerDataProvider initial = databasePath is { } path && File.Exists(path)
                    ? new TimetableBrokerDataProvider(() => DatabaseScheduleLoader.CreateDatabase(path).LoadPlanAsync())
                    : new EmptyDataProvider();
                return new SwitchableDataProvider(initial, configuredPath);
            });
            services.AddSingleton<IBrokerDataProvider>(sp => sp.GetRequiredService<SwitchableDataProvider>());
            return services;
        }
    }
}
