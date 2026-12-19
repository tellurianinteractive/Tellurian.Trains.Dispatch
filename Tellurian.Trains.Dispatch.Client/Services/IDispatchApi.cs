using Microsoft.AspNetCore.Components.Forms;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Client.Services;

public interface IDispatchApi
{
    Task<IReadOnlyList<DispatcherSummaryData>> GetDispatchersAsync(CancellationToken cancellationToken = default);
    Task<StationDisplayData?> GetStationAsync(int id, string trainsAhead, string? view, string? order, CancellationToken cancellationToken = default);
    Task<TrainRegisterDisplayData?> GetRegisterAsync(int id, CancellationToken cancellationToken = default);
    Task<TrainOverviewDisplayData> GetTrainOverviewAsync(string? stretches, CancellationToken cancellationToken = default);
    Task<TextsData> GetTextsAsync(string path, CancellationToken cancellationToken = default);
    Task SetLanguageAsync(string language, CancellationToken cancellationToken = default);
    Task<ActionResultData> ExecuteAsync(ActionData action, CancellationToken cancellationToken = default);
    Task<ActionResultData> ChangeTrackAsync(TrackChoiceData track, CancellationToken cancellationToken = default);
    Task SetDispatchedByPhoneAsync(DispatcherSummaryData station, bool isDispatchedByPhone, CancellationToken cancellationToken = default);
    Task<SetupData> GetSetupAsync(CancellationToken cancellationToken = default);
    Task<SetupResultData> LoadPlanAsync(IBrowserFile planFile, string clockServerUrl, string clockName, CancellationToken cancellationToken = default);
}
