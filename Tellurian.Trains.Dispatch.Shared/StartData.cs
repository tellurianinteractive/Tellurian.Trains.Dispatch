namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>Where a client starts: the links to what the server has. The only address to know is the server's own.</summary>
public sealed record StartData
{
    /// <summary>The stations that have a dispatcher (a list of <see cref="DispatcherSummaryData"/>).</summary>
    public required string Stations { get; init; }

    /// <summary>Where every active train is (<see cref="TrainOverviewDisplayData"/>).</summary>
    public required string TrainOverview { get; init; }

    /// <summary>The server-sent events of all stations.</summary>
    public required string Events { get; init; }

    /// <summary>The texts of the server's own pages (<see cref="TextsData"/>).</summary>
    public required string Texts { get; init; }

    /// <summary>Whether a timetable is loaded, and where to load one (<see cref="SetupData"/>).</summary>
    public required string Setup { get; init; }

    /// <summary>The description of every address and field (OpenAPI).</summary>
    public required string Description { get; init; }
}
