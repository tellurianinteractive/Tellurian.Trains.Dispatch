namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// A map of the layout with the trains on it, to be drawn as SVG: every coordinate is in drawing units, with y downwards.
/// </summary>
public sealed record TrainMapData
{
    /// <summary>The left edge of the map.</summary>
    public required double X { get; init; }

    /// <summary>The top edge of the map.</summary>
    public required double Y { get; init; }

    /// <summary>The width of the map.</summary>
    public required double Width { get; init; }

    /// <summary>The height of the map.</summary>
    public required double Height { get; init; }

    /// <summary>The size of the places' signatures.</summary>
    public required double PlaceFontSize { get; init; }

    /// <summary>The size of the trains' texts.</summary>
    public required double TrainFontSize { get; init; }

    /// <summary>The lines the track is drawn with, in the order to draw them.</summary>
    public required IReadOnlyList<MapLineData> Lines { get; init; }

    /// <summary>The places.</summary>
    public required IReadOnlyList<MapPlaceData> Places { get; init; }

    /// <summary>The trains.</summary>
    public required IReadOnlyList<MapTrainData> Trains { get; init; }
}
