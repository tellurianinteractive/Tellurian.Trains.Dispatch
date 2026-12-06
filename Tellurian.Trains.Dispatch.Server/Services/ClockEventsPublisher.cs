using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Services;

// Tells every dispatcher when the clock changes, so that their lists follow the time (trains become delayed, and the
// next ones come within the limit) and the clock shows its state.
internal sealed partial class ClockEventsPublisher(IClock clock, DispatchEventService events, TimeProvider systemTime, ILogger<ClockEventsPublisher> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        clock.ReadingChanged += OnReadingChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        clock.ReadingChanged -= OnReadingChanged;
        return Task.CompletedTask;
    }

    private void OnReadingChanged(ClockReading reading) => _ = PublishAsync(reading);

    private async Task PublishAsync(ClockReading reading)
    {
        try
        {
            await events.PublishAsync(new ClockChangedEvent
            {
                EventType = DispatchEventTypes.ClockChanged,
                Timestamp = systemTime.GetUtcNow(),
                TrainSectionId = 0,
                Train = string.Empty,
                Action = DispatchEventTypes.ClockChanged,
                AffectedDispatcherIds = [],
                Clock = reading.ToData(),
            });
        }
        catch (Exception ex) when (ex is InvalidOperationException or OperationCanceledException)
        {
            LogNotPublished(ex, reading.Time, reading.State);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The clock {ClockTime} {ClockState} could not be published to the dispatchers.")]
    private partial void LogNotPublished(Exception exception, ClockTime? clockTime, ClockState clockState);
}
