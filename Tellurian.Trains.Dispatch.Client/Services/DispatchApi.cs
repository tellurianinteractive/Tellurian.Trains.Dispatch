using Microsoft.AspNetCore.Components.Forms;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Client.Services;

// Apart from the entry point, the client follows the hrefs the server gives. All JSON goes through the
// source-generated DispatchJsonContext, as the trimmed and AOT-compiled client has no reflection.
internal sealed class DispatchApi(HttpClient http) : IDispatchApi
{
    private const string DispatchersPath = "api/v1/dispatchers";
    private const string OverviewPath = "api/v1/trains/overview";
    private const string LanguagePath = "api/v1/texts/language";
    private const string SetupPath = "api/v1/setup";
    private const long MaxPlanFileSize = 50 * 1024 * 1024;

    public async Task<IReadOnlyList<DispatcherSummaryData>> GetDispatchersAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync(DispatchersPath, DispatchJsonContext.Default.ListDispatcherSummaryData, cancellationToken) ?? [];

    // The station's page as the server lays it out: trainsAhead is how many trains ahead, a number or all, in each list
    // of the view (null: the combined list); order flipped lays the lists out from the other side.
    public async Task<StationDisplayData?> GetStationAsync(int id, string trainsAhead, string? view, string? order, CancellationToken cancellationToken = default)
    {
        var query = $"max={Uri.EscapeDataString(trainsAhead)}";
        if (view is not null) query = $"{query}&view={Uri.EscapeDataString(view)}";
        if (!string.IsNullOrEmpty(order)) query = $"{query}&order={Uri.EscapeDataString(order)}";
        using var response = await http.GetAsync($"{DispatchersPath}/{id}/display?{query}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.StationDisplayData, cancellationToken);
    }

    // The station's train register as the server lays it out, the latest entry first.
    public async Task<TrainRegisterDisplayData?> GetRegisterAsync(int id, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync($"{DispatchersPath}/{id}/register", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.TrainRegisterDisplayData, cancellationToken);
    }

    // Where every active train is: stretches is the ids of the timetable stretches to show, null for the whole layout.
    public async Task<TrainOverviewDisplayData> GetTrainOverviewAsync(string? stretches, CancellationToken cancellationToken = default)
    {
        var query = string.IsNullOrEmpty(stretches) ? string.Empty : $"?stretches={Uri.EscapeDataString(stretches)}";
        return await http.GetFromJsonAsync($"{OverviewPath}{query}", DispatchJsonContext.Default.TrainOverviewDisplayData, cancellationToken)
            ?? throw new HttpRequestException("The server gave no overview of trains.");
    }

    public async Task<TextsData> GetTextsAsync(string path, CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync(path, DispatchJsonContext.Default.TextsData, cancellationToken)
            ?? new TextsData { Language = string.Empty, Texts = new Dictionary<string, string>() };

    // The language of the pages without a station, which the server keeps for this browser.
    public async Task SetLanguageAsync(string language, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync($"{LanguagePath}/{Uri.EscapeDataString(language)}", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public Task<ActionResultData> ExecuteAsync(ActionData action, CancellationToken cancellationToken = default) =>
        DoAsync(action.Href, cancellationToken);

    public Task<ActionResultData> ChangeTrackAsync(TrackChoiceData track, CancellationToken cancellationToken = default) =>
        DoAsync(track.Href, cancellationToken);

    private async Task<ActionResultData> DoAsync(string href, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsync(href, content: null, cancellationToken);
        var result = response.Content.Headers.ContentType?.MediaType == MediaTypeNames.Application.Json
            ? await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.ActionResultData, cancellationToken)
            : null;
        return result ?? new ActionResultData { Success = false, Error = response.ReasonPhrase };
    }

    // Follows the station's by-phone link: POST sets it to be dispatched by phone, DELETE with a tablet again.
    public async Task SetDispatchedByPhoneAsync(DispatcherSummaryData station, bool isDispatchedByPhone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(station);
        using var response = isDispatchedByPhone
            ? await http.PostAsync(station.ByPhone, content: null, cancellationToken)
            : await http.DeleteAsync(station.ByPhone, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<SetupData> GetSetupAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync(SetupPath, DispatchJsonContext.Default.SetupData, cancellationToken) ?? new SetupData();

    // The plan file and the clock settings as the form the server's setup endpoint takes.
    public async Task<SetupResultData> LoadPlanAsync(IBrowserFile planFile, string clockServerUrl, string clockName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(planFile);
        await using var stream = planFile.OpenReadStream(MaxPlanFileSize, cancellationToken);
        using var form = new MultipartFormDataContent
        {
            { new StreamContent(stream), "planFile", planFile.Name },
            { new StringContent(clockServerUrl), "clockServerUrl" },
            { new StringContent(clockName), "clockName" },
        };
        using var response = await http.PostAsync(SetupPath, form, cancellationToken);
        var result = response.Content.Headers.ContentType?.MediaType == MediaTypeNames.Application.Json
            ? await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.SetupResultData, cancellationToken)
            : null;
        return result ?? new SetupResultData { Success = false, Error = response.ReasonPhrase };
    }
}
