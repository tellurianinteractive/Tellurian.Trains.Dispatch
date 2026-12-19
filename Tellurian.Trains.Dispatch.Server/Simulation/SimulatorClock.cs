using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Server.Setup;

namespace Tellurian.Trains.Dispatch.Server.Simulation;

// The simulator ("Clock": { "Source": "Simulator" }): the manual clock, running by itself at Simulator:Speed times real
// time, and after each fast minute the simulated dispatchers do what is due. The console's keys still work: Space
// pauses, and the arrow keys step the time, after which the dispatchers catch up.
internal sealed partial class SimulatorClock(
    ManualClock clock,
    IClock dispatchClock,
    IBroker broker,
    BrokerLock brokerLock,
    DispatchSimulator simulator,
    DispatchEventService eventService,
    PlanSetupService setup,
    IOptions<SimulatorSettings> options,
    TimeProvider systemTime,
    ILogger<SimulatorClock> logger) : BackgroundService
{
    private static readonly TimeSpan FastMinute = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var speed = options.Value.Speed > 0 ? options.Value.Speed : new SimulatorSettings().Speed;
        LogStarted(speed, options.Value.StationsLeftToPeople.Count == 0 ? "none" : string.Join(", ", options.Value.StationsLeftToPeople));
        using var timer = new PeriodicTimer(FastMinute / speed, systemTime);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (clock.State == ClockState.Running) clock.Step(FastMinute);
                await DispatchAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    private async Task DispatchAsync(CancellationToken cancellationToken)
    {
        if (!setup.IsPlanLoaded) return;
        try
        {
            await brokerLock.RunAsync(async () =>
            {
                if (broker.OperatingTimeFrom(dispatchClock.Reading.Time).Value is not { } now) return;
                foreach (var action in await simulator.DispatchAsync(now, cancellationToken))
                {
                    await eventService.PublishAsync(action, cancellationToken);
                    LogAction(action.Dispatcher.Signature, action.DisplayName, action.Section);
                }
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The simulation goes on at the next minute; one that cannot be done is no reason to stop the server.
            LogFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Simulator: the clock runs at {Speed} times real time; stations left to people: {Stations}. Space pauses.")]
    private partial void LogStarted(double speed, string stations);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Simulator: {Dispatcher} {Action} {Section}")]
    private partial void LogAction(string dispatcher, string action, TrainSection section);

    [LoggerMessage(Level = LogLevel.Error, Message = "Simulator: dispatching failed.")]
    private partial void LogFailed(Exception exception);
}
