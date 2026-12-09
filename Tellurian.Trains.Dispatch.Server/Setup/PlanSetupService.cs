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
public sealed partial class PlanSetupService(IBrokerDataProvider dataProvider, SetupStore store, IBroker broker, BrokerLock brokerLock, ITrainRegisterProvider register, TimeProvider systemTime, ILogger<PlanSetupService> logger) : IDisposable
{
    private readonly SemaphoreSlim _loading = new(1, 1);

    // Starts dispatching from the configured data, where it was left when the server stopped: the train register is
    // replayed. When the data is in a database that cannot be read, dispatching starts without a timetable
    // instead, waiting for a plan file to be uploaded.
    public Task StartAsync(CancellationToken cancellationToken = default) => brokerLock.RunAsync(async () =>
    {
        try
        {
            await broker.InitAsync(isRestart: true, cancellationToken);
            await KeepStateOnlyForItsTimetableAsync(cancellationToken);
        }
        catch (Exception ex) when (dataProvider is SwitchableDataProvider switchable && IsUnreadableData(ex))
        {
            LogUnreadableDatabase(ex, switchable.DatabasePath);
            switchable.UseNone();
            await broker.InitAsync(isRestart: false, cancellationToken);
        }
    }, cancellationToken);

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
            // The register belongs to the timetable it was recorded with: a new plan starts from scratch.
            await register.ClearAsync(cancellationToken);
            await brokerLock.RunAsync(async () =>
            {
                await broker.InitAsync(isRestart: false, cancellationToken);
                await SaveTimetableFingerprintAsync(TimetableFingerprint(), cancellationToken);
            }, cancellationToken);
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

    // The train register refers to sections, dispatchers and places by the ids they were given when the timetable was
    // loaded. They are the same at the next start only if the timetable is: if it has changed (a new database, an edited
    // plan file), the register recorded for the earlier one is cleared and dispatching starts from scratch.
    private async Task KeepStateOnlyForItsTimetableAsync(CancellationToken cancellationToken)
    {
        var fingerprint = TimetableFingerprint();
        var path = FingerprintPath;
        var recorded = File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : null;
        if (recorded == fingerprint) return;
        if (recorded is not null || register.HasEntries)
        {
            LogStateOfOtherTimetable(store.StateFolder);
            await register.ClearAsync(cancellationToken);
            await broker.InitAsync(isRestart: false, cancellationToken);
            fingerprint = TimetableFingerprint();
        }
        await SaveTimetableFingerprintAsync(fingerprint, cancellationToken);
    }

    private string FingerprintPath => Path.Combine(store.StateFolder, FingerprintFileName);

    private async Task SaveTimetableFingerprintAsync(string fingerprint, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(store.StateFolder);
        await File.WriteAllTextAsync(FingerprintPath, fingerprint, cancellationToken);
    }

    // The trains, calls and sections with their ids, as the train register refers to them.
    private string TimetableFingerprint()
    {
        var lines = broker.TrainSections
            .OrderBy(s => s.Id)
            .Select(s => string.Join('|', s.Id, s.Departure.Id, s.Arrival.Id, s.Departure.Train.Id, s.Departure.Train.Company.Signature, s.Departure.Train.Identity, s.Departure.Train.OperatingDay, s.Departure.At.Id, s.Arrival.At.Id));
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines)));
        return Convert.ToHexString(bytes);
    }

    private const string FingerprintFileName = "timetable.sha256";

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The train register in {StateFolder} was recorded for another timetable; dispatching starts from scratch.")]
    private partial void LogStateOfOtherTimetable(string stateFolder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded the plan {PlanName} uploaded on the start page, kept in {DatabasePath}.")]
    private partial void LogPlanLoaded(string planName, string databasePath);
}
