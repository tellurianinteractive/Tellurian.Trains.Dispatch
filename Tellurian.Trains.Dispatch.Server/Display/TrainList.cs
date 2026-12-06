using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Display;

// One list of a station's trains.
// Place: the direction or neighbour the list is for; null for the list of all trains, and for trains without one.
// Neighbours: The neighbours of the trains in the list, by name.
// Items: The trains, in the order of their time at the station.
public sealed record TrainList(PlaceData? Place, IReadOnlyList<PlaceData> Neighbours, IReadOnlyList<TrainListItem> Items);
