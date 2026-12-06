namespace Tellurian.Trains.Dispatch.Client.Lists;

// How a station's trains are shown.
public enum StationView
{
    // The shown arrivals and departures together in one list (the "Combined list").
    All,

    // One list per direction: the line out of the station, which may lead to several dispatchers.
    ByDirection,

    // One list per neighbouring station (or place, where that end has no dispatcher).
    ByNeighbour,
}
