namespace Tellurian.Trains.Dispatch.Server.Display;

// The configuration section TrainOverview.
public sealed record TrainOverviewSettings
{
    public const string SectionName = "TrainOverview";

    // How long a train is shown after it has arrived at its final destination, in fast clock minutes.
    public int MinutesShownAfterArrival { get; init; } = 10;
}
