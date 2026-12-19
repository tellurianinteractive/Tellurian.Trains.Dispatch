namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>Where the number of a train, or of several on the same track, is in the diagram.</summary>
/// <param name="Key">Identifies the trains, also when they have moved.</param>
/// <param name="Left">The left edge, in percent of the diagram's width.</param>
/// <param name="Top">The top edge, in percent of the diagram's height.</param>
/// <param name="Width">The width, in percent of the diagram's width.</param>
/// <param name="Height">The height, in percent of the diagram's height.</param>
/// <param name="Trains">What to tell about each train.</param>
public sealed record TrainSpotData(string Key, double Left, double Top, double Width, double Height, IReadOnlyList<TrainInfoData> Trains);
