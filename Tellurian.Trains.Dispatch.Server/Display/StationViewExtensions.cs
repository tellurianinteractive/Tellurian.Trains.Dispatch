using Tellurian.Trains.Dispatch.Server.Mapping;

namespace Tellurian.Trains.Dispatch.Server.Display;

public static class StationViewExtensions
{
    extension(StationView view)
    {
        // The panes the trains ahead are counted in.
        public Panes Panes => view switch
        {
            StationView.ByDirection => Panes.Direction,
            StationView.ByNeighbour => Panes.Neighbour,
            StationView.All => Panes.Station,
            _ => throw new ArgumentOutOfRangeException(nameof(view), view, null),
        };
    }

    extension(StationView)
    {
        // The view named in the page address (?view=direction); null when the name is not known.
        public static StationView? FromQueryValue(string? value) => value switch
        {
            null or "" or "all" => StationView.All,
            "direction" => StationView.ByDirection,
            "neighbour" => StationView.ByNeighbour,
            _ => null,
        };
    }
}
