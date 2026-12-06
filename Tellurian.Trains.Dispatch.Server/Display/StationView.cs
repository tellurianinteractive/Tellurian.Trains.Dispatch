namespace Tellurian.Trains.Dispatch.Server.Display;

// How a station's trains are shown: all in one list (the combined list), one list per direction, or one per neighbour.
public enum StationView
{
    All,
    ByDirection,
    ByNeighbour,
}
