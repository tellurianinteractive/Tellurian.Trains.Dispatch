using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Setup;

// The data source of a timetable kept in a database: that timetable, or no data until a plan file is uploaded on the
// start page, when there is no database to load from or it cannot be read.
internal sealed class SwitchableDataProvider(IBrokerDataProvider initial, string? databasePath) : IBrokerDataProvider, ILayoutMapProvider
{
    private volatile IBrokerDataProvider _current = initial;

    // The database an uploaded plan is imported into; null for one named after the plan, in the setup folder.
    public string? DatabasePath { get; } = databasePath;

    public bool HasPlan => _current is not EmptyDataProvider;

    public void Use(IBrokerDataProvider provider) => _current = provider;

    public void UseNone() => _current = new EmptyDataProvider();

    public Task<IEnumerable<OperationPlace>> GetOperationPlacesAsync(CancellationToken cancellationToken = default) => _current.GetOperationPlacesAsync(cancellationToken);
    public Task<IEnumerable<TrackStretch>> GetTrackStretchesAsync(CancellationToken cancellationToken = default) => _current.GetTrackStretchesAsync(cancellationToken);
    public Task<IEnumerable<DispatchStretch>> GetDispatchStretchesAsync(CancellationToken cancellationToken = default) => _current.GetDispatchStretchesAsync(cancellationToken);
    public Task<IEnumerable<Train>> GetTrainsAsync(CancellationToken cancellationToken = default) => _current.GetTrainsAsync(cancellationToken);
    public Task<IEnumerable<TrainStationCall>> GetTrainStationCallsAsync(CancellationToken cancellationToken = default) => _current.GetTrainStationCallsAsync(cancellationToken);
    public Task<TimeSpan> GetScheduleStartTimeAsync(CancellationToken cancellationToken = default) => _current.GetScheduleStartTimeAsync(cancellationToken);
    public Task<DayOfWeek> GetFirstSessionWeekdayAsync(CancellationToken cancellationToken = default) => _current.GetFirstSessionWeekdayAsync(cancellationToken);
    public Task<IEnumerable<TrainSectionDefinition>> GetTrainSectionsAsync(CancellationToken cancellationToken = default) => _current.GetTrainSectionsAsync(cancellationToken);
    public Task<LayoutMap?> GetLayoutMapAsync(CancellationToken cancellationToken = default) =>
        _current is ILayoutMapProvider maps ? maps.GetLayoutMapAsync(cancellationToken) : Task.FromResult<LayoutMap?>(null);
}
