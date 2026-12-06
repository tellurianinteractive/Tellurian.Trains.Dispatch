using System.Globalization;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Client.Services;

// The GUI's texts, from the server in one language: the station's on a station's page, otherwise the browser's.
// Until they are loaded, every text is empty.
public sealed class Texts(IDispatchApi api)
{
    private const string BrowserTextsPath = "api/v1/texts";
    private IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
    private string? _loadedFrom;

    public event Action? Changed;

    public string Language { get; private set; } = string.Empty;

    public string this[string key] => _texts.GetValueOrDefault(key, string.Empty);

    public string Format(string key, params object?[] args) => string.Format(CultureInfo.InvariantCulture, this[key], args);

    // The texts in the browser's language, for pages without a station.
    public Task LoadAsync(CancellationToken cancellationToken = default) => LoadFromAsync(BrowserTextsPath, cancellationToken);

    // The texts in a station's language, or the browser's when it has none.
    public Task LoadForStationAsync(int stationId, CancellationToken cancellationToken = default) =>
        LoadFromAsync($"api/v1/dispatchers/{stationId}/texts", cancellationToken);

    private async Task LoadFromAsync(string path, CancellationToken cancellationToken)
    {
        if (_loadedFrom == path) return;
        var texts = await api.GetTextsAsync(path, cancellationToken);
        _texts = texts.Texts;
        Language = texts.Language;
        _loadedFrom = path;
        Changed?.Invoke();
    }
}
