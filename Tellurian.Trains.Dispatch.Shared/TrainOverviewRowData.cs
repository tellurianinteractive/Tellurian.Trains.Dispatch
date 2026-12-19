namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A train in the overview, as the GUI shows it: each text as it is to be shown.</summary>
public sealed record TrainOverviewRowData
{
    /// <summary>Identifies the row: the train's id.</summary>
    public required int Key { get; init; }

    /// <summary>The train.</summary>
    public required string Train { get; init; }

    /// <summary>Where the train is: a place ("Gårdsjö"), or between two ("Gårdsjö → Tjärby").</summary>
    public required string Where { get; init; }

    /// <summary>True when the train is on the line between two places, false when it is at a place.</summary>
    public required bool IsOnLine { get; init; }

    /// <summary>Where the train ends its run.</summary>
    public required string Destination { get; init; }

    /// <summary>Small texts under where the train is, such as how late it is.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>True when the train is late.</summary>
    public bool IsDelayed { get; init; }
}
