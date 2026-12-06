using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Utilities;
using Tellurian.Trains.Models.Timetables;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Server.Setup;

// Loads a plan file uploaded on the start page when there is no timetable: no data source is configured, or its database
// is missing or cannot be read. The plan is imported into a SQLite database and dispatched from at once, and kept with
// the clock settings for the next start.
public sealed partial class PlanSetupService(IBrokerDataProvider dataProvider, SetupStore store, IBroker broker, TimeProvider systemTime, ILogger<PlanSetupService> logger) : IDisposable
{
    private readonly SemaphoreSlim _loading = new(1, 1);

    // Starts dispatching from the configured data. When it is in a database that cannot be read, dispatching starts
    // without a timetable instead, waiting for a plan file to be uploaded.
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await broker.InitAsync(isRestart: false, cancellationToken);
        }
        catch (Exception ex) when (dataProvider is SwitchableDataProvider switchable && IsUnreadableData(ex))
        {
            LogUnreadableDatabase(ex, switchable.DatabasePath);
            switchable.UseNone();
            await broker.InitAsync(isRestart: false, cancellationToken);
        }
    }

    public SetupState State => store.Load();

    // Raised when an uploaded plan has been loaded and is dispatched from.
    public event Action? PlanLoaded;

    public bool IsPlanLoaded => dataProvider is not SwitchableDataProvider switchable || switchable.HasPlan;

    // A plan can be loaded only when there is no timetable, and only once.
    public bool CanLoadPlan => dataProvider is SwitchableDataProvider { HasPlan: false };

    public async Task<Option<SetupState>> LoadPlanAsync(Stream planFile, string clockServerUrl, string clockName, CancellationToken cancellationToken)
    {
        await _loading.WaitAsync(cancellationToken);
        try
        {
            if (dataProvider is not SwitchableDataProvider { HasPlan: false } switchable)
                return Option<SetupState>.Fail("A timetable is already loaded.");

            Plan plan;
            try
            {
                plan = await PlanFile.ReadAsync(planFile, cancellationToken);
            }
            catch (PlanFileException ex)
            {
                return Option<SetupState>.Fail($"The file is not a plan file saved by the Timetable Planner: {ex.Message}");
            }

            var databasePath = switchable.DatabasePath ?? store.DatabasePathFor(plan.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
            SetAside(databasePath);
            var imported = await DatabaseScheduleLoader.CreateDatabase(databasePath).ImportPlanAsync(plan, cancellationToken);
            if (imported.IsFail) return Option<SetupState>.Fail(imported.Error);

            switchable.Use(new TimetableBrokerDataProvider(plan));
            await broker.InitAsync(isRestart: false, cancellationToken);
            var state = new SetupState { PlanName = plan.Name, PlanDatabasePath = databasePath, ClockServerUrl = clockServerUrl, ClockName = clockName };
            await store.SaveAsync(state, cancellationToken);
            LogPlanLoaded(plan.Name, databasePath);
            PlanLoaded?.Invoke();
            return Option<SetupState>.Success(state);
        }
        finally
        {
            _loading.Release();
        }
    }

    public void Dispose() => _loading.Dispose();

    private static bool IsUnreadableData(Exception exception) =>
        exception is InvalidDataException or FileNotFoundException or IOException or Microsoft.Data.Sqlite.SqliteException or Microsoft.EntityFrameworkCore.DbUpdateException;

    // A database no timetable could be loaded from is kept under another name rather than overwritten.
    private void SetAside(string databasePath)
    {
        if (!File.Exists(databasePath)) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var setAside = $"{databasePath}.unreadable-{systemTime.GetLocalNow():yyyyMMddHHmmss}";
        File.Move(databasePath, setAside);
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            if (File.Exists(databasePath + suffix)) File.Move(databasePath + suffix, setAside + suffix);
        }
        LogSetAside(databasePath, setAside);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The timetable in {DatabasePath} cannot be read; the start page asks for a plan file instead.")]
    private partial void LogUnreadableDatabase(Exception exception, string? databasePath);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The database {DatabasePath}, which could not be read, is kept as {SetAsidePath}.")]
    private partial void LogSetAside(string databasePath, string setAsidePath);

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded the plan {PlanName} uploaded on the start page, kept in {DatabasePath}.")]
    private partial void LogPlanLoaded(string planName, string databasePath);
}
