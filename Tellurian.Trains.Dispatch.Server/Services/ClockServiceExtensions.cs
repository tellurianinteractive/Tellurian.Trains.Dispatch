using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Simulation;

namespace Tellurian.Trains.Dispatch.Server.Services;

public static class ClockServiceExtensions
{
    // The HTTP client reading the Fastclock's event stream.
    public const string FastclockHttpClientName = "Fastclock";
    private const string ManualSource = "Manual";
    private const string FastclockSourceName = "Fastclock";
    private const string SimulatorSource = "Simulator";

    extension(IServiceCollection services)
    {
        // The time for dispatching: one DispatchTime as both the input (ITime), which the clock in use pushes to, and
        // the clock as dispatching reads it (IClock). Each change is published to the dispatchers.
        // "Clock": { "Source": "Fastclock" } follows the Tellurian Fastclock's event stream, the clock set on the start page
        // or as Clock:ServerUrl and Clock:Name. "Clock": { "Source": "Manual" } adds a clock stepped with keys in the
        // server's console, for trying out the GUI. "Clock": { "Source": "Simulator" } is that clock running by itself
        // at Simulator:Speed, with simulated dispatchers at the stations not left to people (SimulatorSettings).
        // With no source, time comes only from what is pushed to ITime.
        public IServiceCollection AddClock(IConfiguration configuration)
        {
            services.AddSingleton<DispatchTime>();
            services.AddSingleton<ITime>(sp => sp.GetRequiredService<DispatchTime>());
            services.AddSingleton<IClock>(sp => sp.GetRequiredService<DispatchTime>());
            services.AddSingleton(TimeProvider.System);
            services.AddHostedService<ClockEventsPublisher>();
            var source = configuration["Clock:Source"];
            if (string.Equals(source, ManualSource, StringComparison.OrdinalIgnoreCase))
            {
                services.AddSingleton(sp => new ManualClock(sp.GetRequiredService<ITime>()));
                services.AddSingleton(new ManualClockStart(IsRunning: false));
                services.AddHostedService<ManualClockConsole>();
            }
            else if (string.Equals(source, SimulatorSource, StringComparison.OrdinalIgnoreCase))
            {
                services.Configure<SimulatorSettings>(configuration.GetSection(SimulatorSettings.SectionName));
                services.AddSingleton(sp => new ManualClock(sp.GetRequiredService<ITime>()));
                services.AddSingleton(new ManualClockStart(IsRunning: true));
                services.AddHostedService<ManualClockConsole>();
                services.AddSingleton(sp => new DispatchSimulator(sp.GetRequiredService<IBroker>(), sp.GetRequiredService<IOptions<SimulatorSettings>>().Value));
                services.AddHostedService<SimulatorClock>();
            }
            else if (string.Equals(source, FastclockSourceName, StringComparison.OrdinalIgnoreCase))
            {
                // The event stream is long lived: lost connections are found by missing heartbeats, not by a timeout.
                services.AddHttpClient(FastclockHttpClientName, http => http.Timeout = Timeout.InfiniteTimeSpan);
                services.AddHostedService<FastclockSource>();
            }
            return services;
        }
    }
}
