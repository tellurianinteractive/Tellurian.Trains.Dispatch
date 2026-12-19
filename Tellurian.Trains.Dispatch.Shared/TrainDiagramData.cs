namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>The diagram of the tracks with the trains.</summary>
public sealed record TrainDiagramData
{
    /// <summary>The diagram: an SVG element, to be put in the page as it is.</summary>
    public required string Svg { get; init; }

    /// <summary>The width of the diagram, in pixels at its normal size.</summary>
    public required double Width { get; init; }

    /// <summary>The height of the diagram, in pixels at its normal size.</summary>
    public required double Height { get; init; }

    /// <summary>Where the trains are in the diagram, to tell more about them.</summary>
    public required IReadOnlyList<TrainSpotData> Trains { get; init; }
}
