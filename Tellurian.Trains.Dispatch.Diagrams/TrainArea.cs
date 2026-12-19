using Tellurian.Trains.Models.Diagrams;

namespace Tellurian.Trains.Dispatch.Diagrams;

/// <summary>Where the numbers of one or more trains on the same track are in a diagram.</summary>
/// <param name="Trains">The trains, as they were given to the diagram, in the order their numbers are written.</param>
/// <param name="Area">The area, in the coordinates of the diagram.</param>
public sealed record TrainArea(IReadOnlyList<DiagramTrain> Trains, DiagramFrame Area);
