namespace Tellurian.Trains.Dispatch;

public static class DispatcherExtensions
{
    extension(IDispatcher? dispatcher)
    {
        /// <summary>
        /// True when the dispatcher works a station dispatched by phone, without a tablet or computer.
        /// </summary>
        public bool IsByPhone => dispatcher is StationDispatcher { Station.IsDispatchedByPhone: true };
    }
}
