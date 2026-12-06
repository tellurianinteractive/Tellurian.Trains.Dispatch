using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch;

public record StationDispatcher(Station Station, IBroker Broker) : IDispatcher
{
    public int Id => Station.Id;
    public string Name => Station.Name;
    public string Signature => Station.Signature;
    public IEnumerable<ActionContext> ArrivalActions => Broker.GetArrivalActionsFor(this, 10);
    public IEnumerable<ActionContext> DepartureActions => Broker.GetDepartureActionsFor(this, 10);

    public IEnumerable<TrainSection> GetArrivals(int maxCount = 10) => Broker.GetArrivalsFor(this, maxCount);
    public IEnumerable<TrainSection> GetDepartures(int maxCount = 10) => Broker.GetDeparturesFor(this, maxCount);
}
