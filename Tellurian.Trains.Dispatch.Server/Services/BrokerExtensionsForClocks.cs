using Tellurian.Trains.Dispatch.Brokers;

namespace Tellurian.Trains.Dispatch.Server.Services;

internal static class BrokerExtensionsForClocks
{
    extension(IBroker broker)
    {
        // Where a clock of the server's own is to start: at the plan's start, or after a restart where dispatching had come
        // to, the latest time in the train register, so that the clock is never before what has been done. A plan loaded
        // clears the register.
        public OperatingTime ClockStart
        {
            get
            {
                var dayStart = broker.ScheduleStartTime;
                return broker.Register.Select(entry => entry.At).OfType<OperatingTime>().MaxBy(at => at.InPeriod(dayStart)) ?? new(1, dayStart);
            }
        }
    }
}
