namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Where every active train is, as the GUI shows it, laid out and worded by the server in the browser's language: on a
/// diagram of the tracks. A train is active from when it is manned until some minutes after its final arrival.
/// </summary>
public sealed record TrainOverviewDisplayData
{
    /// <summary>The href of the server-sent events that tell when the overview is to be reloaded.</summary>
    public required string Events { get; init; }

    /// <summary>The clock, or null while its time is not known.</summary>
    public ClockDisplayData? Clock { get; init; }

    /// <summary>The choices of timetable stretches to show: the whole layout first; empty when there are none.</summary>
    public IReadOnlyList<StretchChoiceData> Stretches { get; init; } = [];

    /// <summary>
    /// The diagram of the timetable stretches shown, with the trains: an SVG element, to be put in the page as it is.
    /// Null when the layout has no track to show.
    /// </summary>
    public string? DiagramSvg { get; init; }
}
