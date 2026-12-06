using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Setup;
using Tellurian.Trains.Models.Timetables.Json;
using Tellurian.Trains.Models.Timetables.Xpln.DataSetProviders;

namespace Tellurian.Trains.Dispatch.Server.Services;

/// <summary>
/// Extension methods for configuring data providers via dependency injection.
/// </summary>
public static class DataProviderServiceExtensions
{
    private const string DefaultDatabaseFolder = "Data";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds the <see cref="IBrokerDataProvider"/> based on configuration.
        /// </summary>
        /// <remarks>
        /// Configuration in appsettings.json:
        /// <code>
        /// "DataProvider": {
        ///   "Source": "Xpln",  // or "Json" or "Database"
        ///   "Xpln": {
        ///     "FilePath": "path/to/file.ods"  // XPLN has no companies, so its trains have none
        ///   },
        ///   "Json": {
        ///     "FilePath": "path/to/plan.json",  // a Timetable Planner plan file, imported into a SQLite database
        ///     "DatabaseFilePath": ""  // optional, defaults to Data/&lt;plan file name&gt;.db
        ///   },
        ///   "Database": {
        ///     "FilePath": "path/to/schedule.db",
        ///     "PlanName": "",  // optional, defaults to the only plan in the database
        ///     "ImportFilePath": "path/to/plan.json"  // optional Timetable Planner plan file
        ///   }
        /// }
        /// </code>
        /// </remarks>
        public IServiceCollection AddBrokerDataProvider(IConfiguration configuration)
        {
            var section = configuration.GetSection("DataProvider");
            var source = section["Source"]?.ToLowerInvariant() ?? "";

            return source switch
            {
                "xpln" => services.AddXplnDataProvider(section),
                "json" => services.AddJsonDataProvider(section),
                "database" => services.AddDatabaseDataProvider(section),
                _ => services.AddUploadedPlanDataProvider()
            };
        }

        private IServiceCollection AddXplnDataProvider(IConfigurationSection section)
        {
            var xplnSection = section.GetSection("Xpln");
            var filePath = xplnSection["FilePath"];

            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new InvalidOperationException(
                    "DataProvider:Xpln:FilePath must be configured when Source is 'Xpln'");
            }

            // Register XPLN import services
            services.AddSingleton<OdsDataSetProvider>();
            services.AddSingleton<TrainCategoriesFromCsvService>();
            services.AddSingleton<XplnTimetableLoader>();

            services.AddSingleton<IBrokerDataProvider>(sp =>
            {
                var env = sp.GetRequiredService<IWebHostEnvironment>();
                var loader = sp.GetRequiredService<XplnTimetableLoader>();

                var fullPath = Path.IsPathRooted(filePath)
                    ? filePath
                    : Path.Combine(env.ContentRootPath, filePath);

                return new TimetableBrokerDataProvider(() => loader.LoadAsync(fullPath));
            });

            return services;
        }

        // A plan file saved by the Timetable Planner, imported into a SQLite database that the server runs from: by default
        // Data/<plan file name>.db, or DatabaseFilePath. It is imported again when the plan file is newer than the database.
        private IServiceCollection AddJsonDataProvider(IConfigurationSection section)
        {
            var jsonSection = section.GetSection("Json");
            var filePath = jsonSection["FilePath"];

            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new InvalidOperationException(
                    "DataProvider:Json:FilePath must be configured when Source is 'Json'");
            }

            return services.AddDatabaseSchedule(env =>
            {
                var planFilePath = FullPath(env, filePath);
                var databaseFilePath = jsonSection["DatabaseFilePath"];
                return new DatabaseScheduleSettings
                {
                    DatabasePath = FullPath(env, string.IsNullOrWhiteSpace(databaseFilePath)
                        ? Path.Combine(DefaultDatabaseFolder, $"{Path.GetFileNameWithoutExtension(planFilePath)}.db")
                        : databaseFilePath),
                    ImportFilePath = planFilePath
                };
            });
        }

        private IServiceCollection AddDatabaseDataProvider(IConfigurationSection section)
        {
            var databaseSection = section.GetSection("Database");
            var filePath = databaseSection["FilePath"];

            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new InvalidOperationException(
                    "DataProvider:Database:FilePath must be configured when Source is 'Database'");
            }

            return services.AddDatabaseSchedule(env =>
            {
                var importFilePath = databaseSection["ImportFilePath"];
                return new DatabaseScheduleSettings
                {
                    DatabasePath = FullPath(env, filePath),
                    PlanName = databaseSection["PlanName"],
                    ImportFilePath = string.IsNullOrWhiteSpace(importFilePath) ? null : FullPath(env, importFilePath)
                };
            });
        }

        // A timetable kept in a database. When there is no database, nor a plan file to import into it, the timetable is
        // uploaded on the start page instead and imported into that database (see PlanSetupService).
        private IServiceCollection AddDatabaseSchedule(Func<IWebHostEnvironment, DatabaseScheduleSettings> settings)
        {
            services.AddSingleton(sp => settings(sp.GetRequiredService<IWebHostEnvironment>()));
            services.AddSingleton<DatabaseScheduleLoader>();
            services.AddSingleton(sp =>
            {
                var scheduleSettings = sp.GetRequiredService<DatabaseScheduleSettings>();
                var loader = sp.GetRequiredService<DatabaseScheduleLoader>();
                var hasData = File.Exists(scheduleSettings.DatabasePath) || File.Exists(scheduleSettings.ImportFilePath);
                IBrokerDataProvider initial = hasData ? new TimetableBrokerDataProvider(() => loader.LoadAsync()) : new EmptyDataProvider();
                return new SwitchableDataProvider(initial, scheduleSettings.DatabasePath);
            });
            services.AddSingleton<IBrokerDataProvider>(sp => sp.GetRequiredService<SwitchableDataProvider>());
            return services;
        }

        private static string FullPath(IWebHostEnvironment env, string path) =>
            Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path);

    }
}


/// <summary>
/// Empty data provider for when no data source is configured.
/// </summary>
internal sealed class EmptyDataProvider : IBrokerDataProvider
{
    public Task<IEnumerable<Tellurian.Trains.Dispatch.Layout.OperationPlace>> GetOperationPlacesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<Tellurian.Trains.Dispatch.Layout.OperationPlace>>([]);

    public Task<IEnumerable<Tellurian.Trains.Dispatch.Layout.TrackStretch>> GetTrackStretchesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<Tellurian.Trains.Dispatch.Layout.TrackStretch>>([]);

    public Task<IEnumerable<Tellurian.Trains.Dispatch.Layout.DispatchStretch>> GetDispatchStretchesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<Tellurian.Trains.Dispatch.Layout.DispatchStretch>>([]);

    public Task<IEnumerable<Tellurian.Trains.Dispatch.Trains.Train>> GetTrainsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<Tellurian.Trains.Dispatch.Trains.Train>>([]);

    public Task<IEnumerable<Tellurian.Trains.Dispatch.Trains.TrainStationCall>> GetTrainStationCallsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<Tellurian.Trains.Dispatch.Trains.TrainStationCall>>([]);
}
