namespace Tellurian.Trains.Dispatch.Client.Lists;

// The names of the views in the page address, e.g. ?view=direction.
public static class StationViewExtensions
{
    public const string QueryName = "view";

    extension(StationView view)
    {
        // The view's name in the page address, also the panes the API counts trains ahead in (per); null for the default view.
        public string? QueryValue => view switch
        {
            StationView.ByDirection => "direction",
            StationView.ByNeighbour => "neighbour",
            StationView.All => null,
            _ => throw new ArgumentOutOfRangeException(nameof(view), view, null),
        };
    }

    extension(StationView)
    {
        // The view with a name in the page address; all trains in one list when the name is not known.
        public static StationView FromQueryValue(string? value) => value switch
        {
            "direction" => StationView.ByDirection,
            "neighbour" => StationView.ByNeighbour,
            _ => StationView.All,
        };
    }
}
