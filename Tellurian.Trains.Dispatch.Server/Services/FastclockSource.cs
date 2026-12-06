using System.Reflection;
using System.Text.Json;
using System.Threading.Channels;
using Tellurian.Trains.Dispatch.Server.Setup;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.Dispatch.Server.Services;

// The Tellurian Fastclock as the source of time ("Clock": { "Source": "Fastclock" }): follows the clock's event stream
// and pushes each new time and state to ITime. The clock is "Clock:ServerUrl" and "Clock:Name" when configured,
// otherwise the one set on the start page; a plan loaded there switches to its clock. When the clock cannot be reached
// the time is unknown, and the stream is read again after a while.
internal sealed partial class FastclockSource(
    ITime time,
    IConfiguration configuration,
    SetupStore setupStore,
    PlanSetupService setup,
    IHttpClientFactory httpClientFactory,
    TimeProvider systemTime,
    ILogger<FastclockSource> logger) : BackgroundService
{
    private const string UserName = "Train Dispatch";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);
    private static readonly string? ClientVersion = typeof(FastclockSource).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    // Signalled when a plan, with its clock, is loaded on the start page. One signal is enough however many come.
    private readonly Channel<bool> _settingsChanged = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        setup.PlanLoaded += OnPlanLoaded;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                // Follows the clock until another is set up or the server stops.
                using var connection = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                var following = FollowCurrentClockAsync(connection.Token);
                var settingsChanged = _settingsChanged.Reader.ReadAsync(stoppingToken).AsTask();
                await Task.WhenAny(following, settingsChanged);
                await connection.CancelAsync();
                try
                {
                    await following;
                }
                catch (OperationCanceledException) when (connection.IsCancellationRequested)
                {
                    // Stopping, or another clock was set up.
                }
            }
        }
        finally
        {
            setup.PlanLoaded -= OnPlanLoaded;
        }
    }

    private async Task FollowCurrentClockAsync(CancellationToken cancellationToken)
    {
        if (CurrentClock() is { } clock) await FollowAsync(clock, cancellationToken);
        else await Task.Delay(Timeout.InfiniteTimeSpan, systemTime, cancellationToken);
    }

    // Reads the clock's events until cancelled, connecting again after each lost connection.
    private async Task FollowAsync(FastclockSettings clock, CancellationToken cancellationToken)
    {
        using var http = httpClientFactory.CreateClient(ClockServiceExtensions.FastclockHttpClientName);
        http.BaseAddress = clock.ServerAddress;
        var client = http.CreateClockEventsClient();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var pusher = new FastclockEventPusher(time);
                var connected = false;
                await foreach (var clockEvent in client.ReadAsync(clock.Name, UserName, ClientVersion, cancellationToken))
                {
                    if (!connected)
                    {
                        connected = true;
                        LogConnected(clock.Name, clock.ServerAddress);
                    }
                    pusher.Push(clockEvent);
                }
                LogStreamEnded(clock.Name, clock.ServerAddress);
            }
            catch (Exception ex) when (ex is HttpRequestException or TimeoutException or JsonException or IOException)
            {
                LogUnreachable(ex, clock.Name, clock.ServerAddress, RetryDelay);
            }
            time.Unknown();
            await Task.Delay(RetryDelay, systemTime, cancellationToken);
        }
    }

    private FastclockSettings? CurrentClock()
    {
        var setupState = setupStore.Load();
        var serverUrl = Configured("Clock:ServerUrl") ?? setupState.ClockServerUrl;
        var name = Configured("Clock:Name") ?? setupState.ClockName;
        if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(name))
        {
            LogNoClock();
            return null;
        }
        if (!Uri.TryCreate($"{serverUrl.TrimEnd('/')}/", UriKind.Absolute, out var serverAddress) || serverAddress.Scheme is not ("http" or "https"))
        {
            LogInvalidServer(serverUrl);
            return null;
        }
        return new FastclockSettings(serverAddress, name.Trim());
    }

    private string? Configured(string key) => configuration[key] is { } value && !string.IsNullOrWhiteSpace(value) ? value : null;

    private void OnPlanLoaded() => _settingsChanged.Writer.TryWrite(true);

    private sealed record FastclockSettings(Uri ServerAddress, string Name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Following the clock {ClockName} at {ClockServer}.")]
    private partial void LogConnected(string clockName, Uri clockServer);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The clock {ClockName} at {ClockServer} ended its event stream; connecting again.")]
    private partial void LogStreamEnded(string clockName, Uri clockServer);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The clock {ClockName} at {ClockServer} cannot be reached; trying again in {RetryDelay}.")]
    private partial void LogUnreachable(Exception exception, string clockName, Uri clockServer, TimeSpan retryDelay);

    [LoggerMessage(Level = LogLevel.Information, Message = "No clock is set up yet; the time is followed once a clock is given on the start page or as Clock:ServerUrl and Clock:Name.")]
    private partial void LogNoClock();

    [LoggerMessage(Level = LogLevel.Error, Message = "The clock's server address {ClockServer} is not a web address; no clock is followed.")]
    private partial void LogInvalidServer(string clockServer);
}
