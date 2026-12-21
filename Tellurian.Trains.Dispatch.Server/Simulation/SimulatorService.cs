using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Server.Setup;

namespace Tellurian.Trains.Dispatch.Server.Simulation;

// Runs the simulator ("Clock": { "Source": "Simulator" }): its clock goes Simulator:Speed times faster than real time, and
// after each fast minute the simulated dispatchers do what is due. Space in the server's console pauses and resumes it.
internal sealed partial class SimulatorService(
    SimulatorClock clock,
    IClock dispatchClock,
    IBroker broker,
    BrokerLock brokerLock,
    DispatchSimulator simulator,
    DispatchEventService eventService,
    PlanSetupService setup,
    IOptions<SimulatorSettings> options,
    TimeProvider systemTime,
    ILogger<SimulatorService> logger) : BackgroundService
{
    private static readonly TimeSpan FastMinute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan KeyPollInterval = TimeSpan.FromMilliseconds(100);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var speed = options.Value.Speed > 0 ? options.Value.Speed : new SimulatorSettings().Speed;
        LogStarted(speed, options.Value.StationsLeftToPeople.Count == 0 ? "none" : string.Join(", ", options.Value.StationsLeftToPeople));
        setup.PlanLoaded += RunThePlan;
        try
        {
            RunThePlan();
            await Task.WhenAll(RunAsync(FastMinute / speed, stoppingToken), ReadKeysAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
        finally
        {
            setup.PlanLoaded -= RunThePlan;
        }
    }

    private void RunThePlan() => clock.RunFrom(broker.ClockStart, broker.ScheduleStartTime);

    private async Task RunAsync(TimeSpan minute, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(minute, systemTime);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            clock.Tick();
            await DispatchAsync(cancellationToken);
        }
    }

    private async Task ReadKeysAsync(CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected) return;
        while (true)
        {
            if (!Console.KeyAvailable)
            {
                await Task.Delay(KeyPollInterval, cancellationToken);
            }
            else if (Console.ReadKey(intercept: true).Key == ConsoleKey.Spacebar)
            {
                clock.PauseOrResume();
                LogState(clock.State);
            }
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
                foreach (var agreement in await simulator.AcceptProposalsAsync(now, cancellationToken))
                {
                    await eventService.PublishAsync(agreement, LineAgreementAction.Accept, cancellationToken);
                }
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Simulator: the clock runs at {Speed} times real time; stations left to people: {Stations}. Space pauses and resumes.")]
    private partial void LogStarted(double speed, string stations);

    [LoggerMessage(Level = LogLevel.Information, Message = "Simulator: the clock is {State}")]
    private partial void LogState(ClockState state);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Simulator: {Dispatcher} {Action} {Section}")]
    private partial void LogAction(string dispatcher, string action, TrainSection section);

    [LoggerMessage(Level = LogLevel.Error, Message = "Simulator: dispatching failed.")]
    private partial void LogFailed(Exception exception);
}
