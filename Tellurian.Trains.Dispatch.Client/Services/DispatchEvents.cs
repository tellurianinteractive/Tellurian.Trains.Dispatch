using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Tellurian.Trains.Dispatch.Client.Services;

// A dispatcher's stream of server-sent events, through the browser's EventSource, which reconnects by itself.
// The events only say that something has changed: the page then reloads from the server, the source of truth.
// Owned and disposed by the page that opens it.
public sealed partial class DispatchEvents(IJSRuntime js, ILogger<DispatchEvents> logger) : IAsyncDisposable
{
    private IJSObjectReference? _module;
    private IJSObjectReference? _source;
    private DotNetObjectReference<DispatchEvents>? _self;
    private string? _url;

    // Raised on each event, and when the stream is opened or reopened, since events may have been missed.
    public event Func<Task>? Changed;

    // Raised when the stream is opened (true) or lost (false).
    public event Func<bool, Task>? ConnectionChanged;

    public async Task OpenAsync(string url, CancellationToken cancellationToken = default)
    {
        await CloseAsync(cancellationToken);
        _url = url;
        try
        {
            _module ??= await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, BrowserModules.StationPage);
            _self ??= DotNetObjectReference.Create(this);
            _source = await _module.InvokeAsync<IJSObjectReference>("openEvents", cancellationToken, url, _self);
        }
        catch (JSException ex)
        {
            LogNotOpened(ex, url);
            await OnLostAsync();
        }
    }

    [JSInvokable]
    public async Task OnOpenedAsync()
    {
        if (ConnectionChanged is not null) await ConnectionChanged(true);
        if (Changed is not null) await Changed();
    }

    [JSInvokable]
    public async Task OnEventAsync()
    {
        if (Changed is not null) await Changed();
    }

    [JSInvokable]
    public async Task OnLostAsync()
    {
        if (ConnectionChanged is not null) await ConnectionChanged(false);
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        try
        {
            if (_module is not null) await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and the module with it.
        }
        _module = null;
        _self?.Dispose();
    }

    private async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        if (_source is null) return;
        var source = _source;
        _source = null;
        try
        {
            await source.InvokeVoidAsync("close", cancellationToken);
            await source.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and the browser closes the stream with it.
        }
        catch (JSException ex)
        {
            LogNotClosed(ex, _url);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The stream of events at {Url} could not be opened; the page is not updated by itself.")]
    private partial void LogNotOpened(Exception exception, string url);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The stream of events at {Url} could not be closed.")]
    private partial void LogNotClosed(Exception exception, string? url);
}
