namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>One list of a station's trains, as the GUI shows it.</summary>
public sealed record TrainListDisplayData
{
    /// <summary>The heading ("Mot Rise"), or null for the combined list.</summary>
    public string? Heading { get; init; }

    /// <summary>A line under the heading, or null.</summary>
    public string? SubHeading { get; init; }

    /// <summary>The trains, in the order of their time at the station.</summary>
    public required IReadOnlyList<TrainRowData> Rows { get; init; }
}
