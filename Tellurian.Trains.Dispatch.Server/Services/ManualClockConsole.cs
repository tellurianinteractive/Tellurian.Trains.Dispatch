using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Setup;

namespace Tellurian.Trains.Dispatch.Server.Services;

// The manual clock ("Clock": { "Source": "Manual" }), stepped with keys in the console the server runs in, for trying
// out the GUI without a real clock. It starts at the plan's first session and start time, also after a plan is uploaded,
// or after a restart at the latest time in the train register;
// running there when used by the simulator, which makes it run.
internal sealed partial class ManualClockConsole(ManualClock clock, IBroker broker, PlanSetupService setup, ManualClockStart start, ILogger<ManualClockConsole> logger) : BackgroundService
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan TenMinutes = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan KeyPollInterval = TimeSpan.FromMilliseconds(50);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        setup.PlanLoaded += StartAtThePlan;
        try
        {
            StartAtThePlan();
            if (Console.IsInputRedirected)
            {
                // Without keys, the clock still starts over at each plan loaded, as long as the server runs.
                LogNoKeys();
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            LogKeys();
            while (!stoppingToken.IsCancellationRequested)
            {
                if (Console.KeyAvailable) Handle(Console.ReadKey(intercept: true));
                else await Task.Delay(KeyPollInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
        finally
        {
            setup.PlanLoaded -= StartAtThePlan;
        }
    }

    // At the plan's start, or after a restart where dispatching had come to: the latest time in the train register, so
    // that the clock is never before what has been done. A plan loaded clears the register, and starts at its start.
    private void StartAtThePlan()
    {
        var dayStart = broker.ScheduleStartTime;
        var latest = broker.Register.Select(entry => entry.At).OfType<OperatingTime>().MaxBy(at => at.InPeriod(dayStart));
        if (latest is null) clock.StartAt(dayStart);
        else clock.StartAt(dayStart, latest);
        if (start.IsRunning) clock.StartOrStop();
        LogTime();
    }

    private void Handle(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.RightArrow or ConsoleKey.OemPlus or ConsoleKey.Add: clock.Step(Minute); break;
            case ConsoleKey.LeftArrow or ConsoleKey.OemMinus or ConsoleKey.Subtract: clock.Step(-Minute); break;
            case ConsoleKey.UpArrow: clock.Step(TenMinutes); break;
            case ConsoleKey.DownArrow: clock.Step(-TenMinutes); break;
            case ConsoleKey.PageUp: clock.Step(Hour); break;
            case ConsoleKey.PageDown: clock.Step(-Hour); break;
            case ConsoleKey.N: clock.NextSession(); break;
            case ConsoleKey.Spacebar: clock.StartOrStop(); break;
            case ConsoleKey.R: clock.Reset(); break;
            case ConsoleKey.H: LogKeys(); return;
            default: return;
        }
        LogTime();
    }

    private void LogTime() => LogClock(clock.Time.Days, clock.Time.Hours, clock.Time.Minutes, clock.State);

    [LoggerMessage(Level = LogLevel.Information, Message = "Manual clock: day {Day} {Hours:D2}:{Minutes:D2} {State}")]
    private partial void LogClock(int day, int hours, int minutes, ClockState state);

    [LoggerMessage(Level = LogLevel.Information, Message = "Manual clock keys: → ← one minute, ↑ ↓ ten minutes, PageUp PageDown one hour, N next session, Space start/stop, R reset, H these keys.")]
    private partial void LogKeys();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The manual clock cannot read keys, since the console input is redirected; it stays at the plan's start.")]
    private partial void LogNoKeys();
}

// Whether the manual clock is running when it starts at the plan: only when something makes it run, as the simulator does.
internal sealed record ManualClockStart(bool IsRunning);
